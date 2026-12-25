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
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using GPhys.Types.Filmmaker;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace GPhys
{
    internal static class Log
    {
        public static void Chatty(string message) => Debug.Log(message);
        public static void Info(string message) => Debug.Log(message);
        public static void Warn(string message) => Debug.LogWarning(message);
        public static void Error(string message) => Debug.LogError(message);
    }
}

[DefaultExecutionOrder(100)]
public sealed class FilmmakerRegression : MonoBehaviour
{
    public Material red, green, blue, white, particle;
    public GameObject dancer;
    public AudioClip compressedTone;
    public GameObject baseFloor;
    public Material arrayMaterial;
    public Material proceduralMaterial;

    private string resultPath;
    private string ffmpeg;
    private string work;
    private string currentCase = "startup";
    private readonly List<string> passed = new List<string>();
    private bool failed;

    private FilmTestHost host;
    private FilmTake take;
    private FilmLibrary library;
    private FilmProject project;
    private FilmRecordingClip clip;
    private int npcTrack, crateTrack, sparksTrack, muzzleTrack;
    private readonly List<Vector3> npcPositions = new List<Vector3>();
    private readonly List<Quaternion> npcRotations = new List<Quaternion>();
    private readonly List<Vector3> cratePositions = new List<Vector3>();
    private AudioClip tone;

    private const int Fps = 30;
    private const int DeathFrame = 30;

    void Start()
    {
        string[] args = Environment.GetCommandLineArgs();
        resultPath = Arg(args, "-filmTestResult") ?? Path.Combine(Application.temporaryCachePath, "film-result.txt");
        ffmpeg = Arg(args, "-ffmpeg");
        only = Arg(args, "-filmTestOnly");
        work = Path.Combine(Application.temporaryCachePath, "FilmTest-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(work);
        host = new FilmTestHost { DataRootOverride = work };
        Application.logMessageReceived += LogFailure;
        StartCoroutine(Run());
    }

    private static string Arg(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    void LogFailure(string condition, string trace, LogType type)
    {
        if (failed || type is not (LogType.Exception or LogType.Error or LogType.Assert or LogType.Warning)) return;
        if (type == LogType.Warning && condition.StartsWith("[FilmTest]")) return;
        if (condition.Contains("FMOD") || condition.Contains("audio device")) return;
        failed = true;
        File.WriteAllText(resultPath, $"FAIL {currentCase}: {condition}\n{trace}\nPassed before failure: {string.Join(", ", passed)}");
        Application.Quit(1);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Near(Vector3 a, Vector3 b, float tolerance, string message)
    {
        if ((a - b).magnitude > tolerance) throw new Exception($"{message}: expected {b:F4}, got {a:F4}");
    }

    private static void Near(float a, float b, float tolerance, string message)
    {
        if (Mathf.Abs(a - b) > tolerance) throw new Exception($"{message}: expected {b:R}, got {a:R}");
    }

    private void Pass()
    {
        passed.Add(currentCase);
        Debug.Log("[FilmTest] PASS " + currentCase);
    }

    private string only;

    IEnumerator Run()
    {
        yield return null;
        if (only == "stress")
        {
            yield return StressLobby();
            if (failed) yield break;
            File.WriteAllText(resultPath, $"PASS {passed.Count} cases: {string.Join(", ", passed)}");
            Application.Quit(0);
            yield break;
        }
        if (only == "blobulator")
        {
            yield return ProceduralSurfaces();
            if (!failed) File.WriteAllText(resultPath, $"PASS {passed.Count} cases: {string.Join(", ", passed)}");
            Application.Quit(failed ? 1 : 0);
            yield break;
        }
        Curves();
        ProjectJson();
        yield return Record();
        Playback();
        yield return RecordBigScene();
        yield return StressLobby();
        yield return SaveAndLoad();
        yield return BakedArrays();
        yield return DetachedNpcBody();
        yield return ProceduralSurfaces();
        Audio();
        yield return Export();
        yield return InternalPngExport();
        yield return MapLoading();
        yield return EditorUi();
        if (failed) yield break;
        File.WriteAllText(resultPath, $"PASS {passed.Count} cases: {string.Join(", ", passed)}");
        try { Directory.Delete(work, true); } catch (Exception) { }
        Application.Quit(0);
    }


    IEnumerator DetachedNpcBody()
    {
        currentCase = "detached NPC body continues as a ragdoll with prop capture disabled";
        var actor = new GameObject("Studio actor");
        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.transform.SetParent(actor.transform, false);
        host.PairActor = actor;
        var capture = new FilmRecorder(host, new FilmRecordSettings {
            sampleRate = Fps, recordProps = false, recordAudioEvents = false, recordLiveMix = false,
            recordPovCamera = false, recordMicrophone = false, recordVoices = false
        }) { Filter = go => go == actor || go == body };
        capture.Begin(0, "Body");
        body.transform.SetParent(null, true);
        host.PairBody = body;
        host.PairActor = null;
        capture.Tick(1.0 / Fps, true);
        body.transform.position = Vector3.up;
        capture.Tick(2.0 / Fps, true);
        var take = capture.End(3.0 / Fps);
        var live = take.recording.tracks.Single(t => t.kind == FilmTrackKind.Npc);
        var dead = take.recording.tracks.Single(t => t.kind == FilmTrackKind.Ragdoll);
        Require(live.endFrame == 1 && dead.startFrame == 1 && dead.FrameCount >= 2, "A gap or double body at death");
        host.PairBody = null;
        foreach (var template in take.templates.Values) FilmTemplates.DestroyTemplate(template);
        Object.Destroy(actor);
        Object.Destroy(body);
        yield return null;
        Pass();
    }

    IEnumerator ProceduralSurfaces()
    {
        currentCase = "blobulator procedural geometry, paint and backwards seeking";
        var source = new GameObject("Procedural gel fixture", typeof(MeshFilter), typeof(MeshRenderer));
        var mesh = new Mesh { name = "Procedural gel fixture mesh" };
        mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
        mesh.triangles = new[] { 0, 1, 2 };
        mesh.RecalculateNormals();
        source.GetComponent<MeshFilter>().sharedMesh = mesh;
        var material = new Material(proceduralMaterial) { name = "Procedural fixture paint" };
        var paint = new Texture2D(8, 8, TextureFormat.RGBA32, false, true);
        var pixels = new Color32[64];
        pixels[27] = new Color32(255, 0, 0, 255);
        paint.SetPixels32(pixels); paint.Apply();
        material.SetTexture("_PaintMap", paint);
        material.SetColor("_PulseColor", Color.red);
        source.GetComponent<Renderer>().sharedMaterial = material;
        FilmDynamicSurface.Attach(source.GetComponent<Renderer>(), true, "_PaintMap");
        var face = new GameObject("Face").AddComponent<SkinnedMeshRenderer>();
        face.transform.SetParent(source.transform, false);
        var faceMesh = Object.Instantiate(mesh);
        for (int i = 0; i <= 64; i++)
            faceMesh.AddBlendShapeFrame("flex" + i, 100, new[] { Vector3.zero, Vector3.up, Vector3.zero }, null, null);
        face.sharedMesh = faceMesh;
        face.sharedMaterial = material;
        var eyes = new MaterialPropertyBlock();
        eyes.SetVector("_Origin", Vector3.right);
        eyes.SetVector("_Forward", Vector3.forward);
        eyes.SetVector("_Up", Vector3.up);
        eyes.SetVector("_Target", Vector4.zero);
        face.SetPropertyBlock(eyes);
        face.SetBlendShapeWeight(64, 10);
        host.ProceduralSurface = source;
        var recorder = new FilmRecorder(host, new FilmRecordSettings
        {
            recordPovCamera = false, recordAudioEvents = false, recordLiveMix = false,
            recordMicrophone = false, recordVoices = false
        }) { Filter = go => go == source };
        recorder.Begin(0, "Procedural");
        eyes.SetVector("_Target", new Vector4(1, 2, 3, 1));
        face.SetPropertyBlock(eyes);
        face.SetBlendShapeWeight(64, 85);
        mesh.Clear();
        mesh.vertices = new[] { Vector3.zero, Vector3.right * 2, Vector3.up, new Vector3(2, 1, 0) };
        mesh.triangles = new[] { 0, 1, 2, 1, 3, 2 };
        mesh.RecalculateNormals();
        pixels[27] = new Color32(0, 0, 255, 200);
        paint.SetPixels32(pixels); paint.Apply();
        material.SetColor("_PulseColor", Color.blue);
        recorder.Tick(1.0 / Fps, true);
        eyes.SetVector("_Target", Vector4.zero);
        face.SetPropertyBlock(eyes);
        face.SetBlendShapeWeight(64, 0);
        mesh.Clear();
        Array.Clear(pixels, 0, pixels.Length);
        paint.SetPixels32(pixels); paint.Apply();
        material.SetColor("_PulseColor", Color.green);
        recorder.Tick(2.0 / Fps, true);
        var recorded = recorder.End(3.0 / Fps);
        recorded.recording.id = "procedural";
        host.ProceduralSurface = null;
        Require(recorded.recording.tracks.Count == 1, "The procedural surface must have one track.");
        var track = recorded.recording.tracks[0];
        Require(track.surfaces.Count == 1 && track.surfaces[0].frames.Count >= 3, "Missing procedural surface samples.");
        var localLibrary = new FilmLibrary(host);
        localLibrary.Add(recorded);
        var reference = new FilmRecordingRef { id = "procedural", name = "Procedural" };
        string folder = Path.Combine(work, "procedural");
        localLibrary.SaveRecording(folder, reference);
        var movie = new FilmProject();
        var movieClip = new FilmRecordingClip { id = "procedural-clip", recordingId = "procedural" };
        movie.clips.Add(movieClip);

        void Verify(FilmLibrary assets)
        {
            var playback = new FilmPlayback(assets);
            playback.Sync(movie);
            var puppet = playback.FindPuppet(movieClip.id, track.id);
            Require(puppet != null, "Missing procedural puppet.");
            foreach (int frame in new[] { 0, 1, 2, 1, 0, 2 })
            {
                playback.Evaluate(movie, frame / (float)Fps);
                var replay = puppet.root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                replay.GetPropertyBlock(eyes);
                Require(eyes.GetVector("_Target") == (frame == 1 ? new Vector4(1, 2, 3, 1) : Vector4.zero), "Gaze seek");
                Require(replay.sharedMesh.GetBlendShapeIndex("flex64") == 64, "Missing face geometry.");
                var delta = new Vector3[3];
                replay.sharedMesh.GetBlendShapeFrameVertices(64, 0, delta, null, null);
                Require(delta[1] == Vector3.up, "Lost facial deformation.");
                Near(replay.GetBlendShapeWeight(64), frame == 0 ? 10 : frame == 1 ? 85 : 0, .01f, "Expression seek");
                var shape = puppet.root.GetComponent<MeshFilter>().sharedMesh;
                Require(shape.vertexCount == (frame == 0 ? 3 : frame == 1 ? 4 : 0), "Procedural topology did not seek correctly.");
                var shown = puppet.root.GetComponent<Renderer>().sharedMaterial;
                var texture = (Texture2D)shown.GetTexture("_PaintMap");
                var pixel = texture.GetPixel(3, 3);
                Require(frame == 2 ? pixel.a < .01f : frame == 1 ? pixel.b > .99f && pixel.a > .77f && pixel.a < .80f : pixel.r > .99f && pixel.a > .99f,
                    "Paint coverage, colour or erasure did not seek correctly.");
                Color pulse = shown.GetColor("_PulseColor");
                Require(frame == 0 ? pulse.r > .99f : frame == 1 ? pulse.b > .99f : pulse.g > .99f,
                    "The procedural material retained a later state.");
            }
            playback.Destroy();
        }
        Verify(localLibrary);
        Require(mesh.vertexCount == 0 && paint.GetPixel(3, 3).a == 0 && material.GetColor("_PulseColor") == Color.green,
            "Playback modified the live blob surface.");
        Object.Destroy(source); Object.Destroy(mesh); Object.Destroy(faceMesh); Object.Destroy(material); Object.Destroy(paint);
        yield return null;
        localLibrary.Clear();
        var reloaded = new FilmLibrary(host);
        var loaded = reloaded.LoadRecording(folder, reference);
        Require(loaded.recording.tracks[0].surfaces.Count == 1, "Saved recording lost procedural samples.");
        Verify(reloaded);
        reloaded.Clear();
        Pass();
    }

    void Curves()
    {
        currentCase = "curves";
        var c = new FilmCurve("t", 3f);
        Near(c.Evaluate(5f), 3f, 1e-6f, "Unkeyed curve returns its default");
        c.SetKey(0f, 0f, FilmInterp.Linear);
        c.SetKey(1f, 10f, FilmInterp.Linear);
        Near(c.Evaluate(0.5f), 5f, 1e-4f, "Linear midpoint");
        Near(c.Evaluate(-1f), 0f, 1e-6f, "Before first key holds the first value");
        Near(c.Evaluate(9f), 10f, 1e-6f, "After last key holds the last value");
        c.SetInterpolation(0, FilmInterp.Constant);
        Near(c.Evaluate(0.99f), 0f, 1e-6f, "Constant interpolation holds");
        c.SetKey(0f, 2f, FilmInterp.Linear);
        Require(c.Count == 2, "Setting a key at an existing time replaces it");
        Near(c.Evaluate(0.5f), 6f, 1e-4f, "Replaced key value");

        var peak = new FilmCurve("peak", 0f);
        peak.SetKey(0f, 0f); peak.SetKey(1f, 1f); peak.SetKey(2f, 0f);
        float max = float.MinValue;
        for (float t = 0f; t <= 2f; t += 0.01f) max = Mathf.Max(max, peak.Evaluate(t));
        Require(max <= 1.0001f, "Spline overshoots a local maximum: " + max);
        Near(peak.Evaluate(1f), 1f, 1e-5f, "Spline passes through keys");

        int moved = peak.MoveKey(0, 3f, 5f);
        Require(moved == 2 && peak.keys[2].t == 3f && peak.keys[0].t == 1f, "MoveKey keeps keys sorted");
        Require(peak.RemoveKey(3f) && peak.Count == 2, "RemoveKey");

        var ramp = new FilmCurve("ramp", 0f);
        for (int i = 0; i <= 20; i++) ramp.SetKey(i * 0.1f, i * 0.5f, FilmInterp.Linear);
        int removed = ramp.Simplify(0.001f);
        Require(ramp.Count == 2 && removed == 19, $"Simplify should leave the 2 end keys of a straight ramp, left {ramp.Count}");
        Near(ramp.Evaluate(1.37f), 6.85f, 1e-3f, "Simplified ramp keeps its shape");

        var shifted = ramp.Clone();
        shifted.ShiftKeys(0f, 10f, 1f);
        Near(shifted.Evaluate(1.5f), 2.5f, 1e-3f, "ShiftKeys moves keys in time");
        Near(ramp.Evaluate(0.5f), 2.5f, 1e-3f, "Clone is independent");

        var q = new FilmQuatCurve("r", Quaternion.identity);
        q.SetKey(0f, Quaternion.identity);
        q.SetKey(1f, Quaternion.Euler(0f, 170f, 0f));
        q.SetKey(2f, Quaternion.Euler(0f, 340f, 0f));
        float error = Quaternion.Angle(q.Evaluate(1.5f), Quaternion.Euler(0f, 255f, 0f));
        Require(error < 8f, "Quaternion curve should turn continuously through 255 degrees, off by " + error);
        Require(Quaternion.Angle(q.Evaluate(2f), Quaternion.Euler(0f, 340f, 0f)) < 0.1f, "Quaternion end key");

        var v = new FilmVec3Curve("p", Vector3.one);
        v.SetKey(0f, Vector3.zero);
        v.SetKey(2f, new Vector3(2f, 4f, 6f));
        Near(v.Evaluate(2f), new Vector3(2f, 4f, 6f), 1e-4f, "Vector curve key");
        Require(v.IsAnimated, "Vector curve is animated after keys");
        Pass();
    }


    void ProjectJson()
    {
        currentCase = "project json round trip";
        var p = new FilmProject { name = "Json Test" };
        var cam = new FilmCameraData { id = p.NewId("cam"), name = "A" };
        cam.position.SetKey(0f, Vector3.zero);
        cam.position.SetKey(2f, new Vector3(1f, 2f, 3f));
        cam.rotation.SetKey(1f, Quaternion.Euler(10f, 20f, 30f));
        cam.fov.SetKey(0.5f, 35f, FilmInterp.EaseIn);
        cam.attach = new FilmAttachment { ownerId = "clip9", trackId = 4, node = 2 };
        p.cameras.Add(cam);
        var light = new FilmLightData { id = p.NewId("light"), type = LightType.Spot };
        light.color.SetKey(1f, Color.magenta);
        p.lights.Add(light);
        p.clips.Add(new FilmRecordingClip { id = "clip9", recordingId = "rec1", start = 2f, trimIn = 0.5f, speed = 1.5f, hiddenTracks = new List<int> { 3, 7 } });
        var bone = p.GetOrAddBone("clip9", 4, 3, "Head", true);
        bone.rotation.SetKey(0.25f, Quaternion.Euler(0f, 45f, 0f));
        p.titles.Add(new FilmTitle { id = "t1", text = "Hello\nWorld" });
        p.markers.Add(new FilmMarker { time = 1.25f, label = "beat" });
        p.effects.fade.SetKey(0f, Color.black);
        p.effects.fade.SetKey(1f, Color.clear);
        p.shots.Add(new FilmShot { id = "s1", cameraId = cam.id, start = 0f, duration = 3f });

        p.render.width = 2560;
        p.render.height = 1440;

        string json = p.ToJson();
        var raw = Newtonsoft.Json.Linq.JObject.Parse(json);
        Require((int?)raw["render"]?["width"] == 2560, "Render settings are written to project.json");
        Require(raw["cameras"]?[0]?["position"] != null, "Camera curves are written to project.json");
        Require(raw["clips"]?[0]?["hiddenTracks"]?.Count() == 2, "Clip data is written to project.json");
        Require(raw["bones"]?.Count() == 1 && raw["titles"]?.Count() == 1 && raw["markers"]?.Count() == 1, "Lists are written to project.json");
        var back = FilmProject.FromJson(json);
        Require(back.render.width == 2560 && back.render.height == 1440, "Render size after round trip");
        var clone = FilmJson.Clone(cam);
        clone.position.SetKey(5f, Vector3.one);
        Require(cam.position.Evaluate(5f) != Vector3.one && clone.name == "A" && clone.attach.trackId == 4, "Clones are deep copies");
        Require(back.ToJson() == json, "Project JSON must survive a round trip unchanged");
        Near(back.cameras[0].position.Evaluate(1f), cam.position.Evaluate(1f), 1e-5f, "Camera curve after round trip");
        Near(back.cameras[0].fov.Evaluate(0.5f), 35f, 1e-5f, "FOV key after round trip");
        Require(back.cameras[0].fov.keys[0].interp == FilmInterp.EaseIn, "Interpolation after round trip");
        Require(back.clips[0].hiddenTracks.SequenceEqual(new[] { 3, 7 }), "Hidden tracks after round trip");
        Require(back.FindBone("clip9", 4, 3) != null, "Bone layer after round trip");
        Require(back.ShotAt(1f)?.id == "s1", "Shot lookup");
        Require(back.nextId == p.nextId, "Id counter survives");
        Near(back.effects.fade.Evaluate(0.5f).a, 0.5f, 0.01f, "Fade curve after round trip");

        var broken = FilmProject.FromJson("{\"name\":\"partial\"}");
        Require(broken != null && broken.cameras != null && broken.effects != null && broken.render != null, "Partial project files are repaired");
        Pass();
    }


    IEnumerator Record()
    {
        currentCase = "record npc destroyed mid-take";
        Object.Instantiate(new GameObject("Ground")).AddComponent<BoxCollider>();

        var npc = new GameObject("TestNpc");
        npc.AddComponent<Rigidbody>().isKinematic = true;
        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Body";
        body.transform.SetParent(npc.transform, false);
        body.GetComponent<Renderer>().sharedMaterial = red;
        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head";
        head.transform.SetParent(npc.transform, false);
        head.transform.localPosition = new Vector3(0f, 1f, 0f);
        head.GetComponent<Renderer>().sharedMaterial = white;

        var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        crate.name = "Crate";
        crate.AddComponent<Rigidbody>().isKinematic = true;
        crate.GetComponent<Renderer>().sharedMaterial = blue;
        var speaker = crate.AddComponent<AudioSource>();
        tone = MakeTone("film-test-tone", 0.4f, 660f);

        var settings = new FilmRecordSettings { sampleRate = Fps, recordPovCamera = true, recordAudioEvents = true, recordLiveMix = false, scanInterval = 0.1f };
        var recorder = new FilmRecorder(host, settings);
        recorder.Filter = go => go.name != "Main Camera" && go.name != "Sun";
        double fakeClock = 0.0;
        recorder.Clock = () => fakeClock;
        FilmAudioPatches.Apply();
        Require(FilmAudioPatches.Applied, "Audio patches should apply in a Mono player");

        GameObject sparks = null, muzzle = null;
        for (int f = 0; f <= 59; f++)
        {
            fakeClock = f / (double)Fps;
            if (npc != null)
            {
                npc.transform.SetPositionAndRotation(new Vector3(f * 0.1f, 0.5f, 2f), Quaternion.Euler(0f, f * 3f, 0f));
                if (f == 10)
                {
                    sparks = new GameObject("Sparks");
                    sparks.transform.SetParent(npc.transform, false);
                    var ps = sparks.AddComponent<ParticleSystem>();
                    var main = ps.main;
                    main.startLifetime = 2f;
                    main.startSpeed = 1f;
                    var emission = ps.emission;
                    emission.rateOverTime = 60f;
                    sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial = particle;
                    ps.Play();
                }
                if (f == 12)
                {
                    muzzle = new GameObject("Muzzle");
                    muzzle.transform.SetParent(npc.transform, false);
                    var l = muzzle.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.intensity = 3f;
                    l.color = Color.yellow;
                }
                if (f == 15) body.GetComponent<Renderer>().sharedMaterial = green;
                if (f == 18) muzzle.GetComponent<Light>().enabled = false;
                if (f == 20) head.SetActive(false);
            }
            crate.transform.position = new Vector3(-2f, 0.5f + f * 0.02f, 0f);
            if (f == 5) speaker.PlayOneShot(tone, 0.8f);

            if (f == 0) recorder.Begin(fakeClock, "Test Take");
            else recorder.Tick(fakeClock);
            recorder.Recording.id = "rec1";

            npcPositions.Add(npc != null ? npc.transform.position : Vector3.zero);
            npcRotations.Add(npc != null ? npc.transform.rotation : Quaternion.identity);
            cratePositions.Add(crate.transform.position);
            if (f == DeathFrame) Object.Destroy(npc);
            yield return null;
        }
        fakeClock = 60 / (double)Fps;
        take = recorder.End(fakeClock);
        FilmAudioPatches.Remove();

        var rec = take.recording;
        Require(rec.FrameCount == 61, "Expected 61 frames, got " + rec.FrameCount);
        Near(rec.Duration, 2f, 1e-4f, "Recording duration");
        var npcData = rec.tracks.Find(t => t.label == "TestNpc");
        Require(npcData != null, "The NPC was not recorded. Tracks: " + string.Join(", ", rec.tracks.Select(t => t.label)));
        npcTrack = npcData.id;
        Require(npcData.endReason == FilmTrackEnd.Destroyed, "NPC track should end because it was destroyed, got " + npcData.endReason);
        Require(npcData.endFrame == DeathFrame + 1, $"NPC track should end at frame {DeathFrame + 1}, got {npcData.endFrame}");
        Require(take.templates.TryGetValue(npcTrack, out var template) && template != null, "The destroyed NPC's template must survive");
        Require(template.GetComponentsInChildren<Renderer>(true).Length >= 2, "The template keeps the NPC's renderers");
        var crateData = rec.tracks.Find(t => t.label == "Crate");
        Require(crateData != null && crateData.endReason == FilmTrackEnd.RecordingStopped, "Crate track");
        crateTrack = crateData.id;
        Require(rec.tracks.Exists(t => t.kind == FilmTrackKind.Camera), "Player view camera track");
        Require(npcData.renderers.Exists(r => r.materials != null && r.materials.Count > 0), "Material change was recorded");
        int headNode = npcData.FindNode("Head");
        Require(headNode > 0 && npcData.nodes[headNode].active != null && npcData.nodes[headNode].active.Count > 0, "Head deactivation was recorded");
        var sparksData = rec.tracks.Find(t => t.label == "Sparks");
        Require(sparksData != null && sparksData.parentTrack == npcTrack && sparksData.kind == FilmTrackKind.Effect, "Spawned particle system became a child effect track");
        Require(sparksData.particles.Count == 1, "Particle system data recorded, got " + sparksData.particles.Count);
        Require(sparksData.startFrame >= 10 && sparksData.startFrame <= 13, "Sparks track starts when spawned, got " + sparksData.startFrame);
        Require(sparksData.endReason == FilmTrackEnd.Destroyed && sparksData.endFrame == DeathFrame + 1, "Sparks end with their NPC");
        sparksTrack = sparksData.id;
        var muzzleData = rec.tracks.Find(t => t.label == "Muzzle");
        Require(muzzleData != null && muzzleData.parentTrack == npcTrack && muzzleData.lights.Count == 1, "Spawned light became a child track with light data");
        muzzleTrack = muzzleData.id;
        Require(rec.audioEvents.Count >= 1, "The one-shot sound was recorded");
        var ev = rec.audioEvents[0];
        Near(ev.time, 5f / Fps, 0.02f, "Sound event time");
        Require(ev.track == crateTrack, "Sound event is bound to the crate track, got " + ev.track);
        Require(rec.audioEvents.Count(e => e.clip == ev.clip) == 1, "PlayOneShot overloads must not double-record");
        Require(rec.FindClip(ev.clip) != null, "Sound clip info");
        Object.Destroy(crate);
        yield return null;
        Pass();
    }

    private static AudioClip MakeTone(string name, float seconds, float hz)
    {
        int rate = 44100;
        var data = new float[Mathf.RoundToInt(seconds * rate)];
        for (int i = 0; i < data.Length; i++) data[i] = Mathf.Sin(i * hz * 2f * Mathf.PI / rate) * 0.5f;
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }


    void Playback()
    {
        currentCase = "non-destructive playback";
        library = new FilmLibrary(host);
        library.Add(take);
        project = new FilmProject { name = "Playback Test" };
        project.recordings.Add(new FilmRecordingRef { id = "rec1", name = "Test Take", duration = take.recording.Duration, sampleRate = Fps, trackCount = take.recording.tracks.Count });
        clip = new FilmRecordingClip { id = project.NewId("clip"), recordingId = "rec1", name = "Test Take" };
        project.clips.Add(clip);
        var playback = new FilmPlayback(library);
        playback.Sync(project);

        for (int pass = 0; pass < 3; pass++)
        {
            var frames = pass == 1 ? Enumerable.Range(0, 60).Reverse() : Enumerable.Range(0, 60);
            foreach (int f in frames)
            {
                playback.Evaluate(project, f / (float)Fps);
                var puppet = playback.FindPuppet(clip.id, npcTrack);
                Require(puppet != null, "NPC puppet missing");
                if (f <= DeathFrame)
                {
                    Require(puppet.visible, $"NPC must be visible at frame {f} (pass {pass})");
                    Near(puppet.nodes[0].position, npcPositions[f], 2e-3f, $"NPC position at frame {f}");
                    Require(Quaternion.Angle(puppet.nodes[0].rotation, npcRotations[f]) < 0.5f, $"NPC rotation at frame {f}");
                }
                else Require(!puppet.visible, $"NPC must be hidden after it died (frame {f})");
            }
        }

        var npc = playback.FindPuppet(clip.id, npcTrack);
        Require(npc.root != null, "The puppet object itself is never destroyed by playback");
        var bodyRenderer = npc.renderers.First(r => r != null && r.name == "Body");
        playback.Evaluate(project, 5f / Fps);
        Require(bodyRenderer.sharedMaterial == red, "Body is red before the change, got " + bodyRenderer.sharedMaterial);
        playback.Evaluate(project, 20f / Fps);
        Require(bodyRenderer.sharedMaterial == green, "Body is green after the change");
        playback.Evaluate(project, 5f / Fps);
        Require(bodyRenderer.sharedMaterial == red, "Body returns to red when scrubbing back");

        var headNode = npc.nodes.First(n => n != null && n.name == "Head");
        playback.Evaluate(project, 10f / Fps);
        Require(headNode.gameObject.activeSelf, "Head active before frame 20");
        playback.Evaluate(project, 25f / Fps);
        Require(!headNode.gameObject.activeSelf, "Head inactive after frame 20");

        var sparks = playback.FindPuppet(clip.id, sparksTrack);
        Require(sparks != null, "Sparks puppet");
        var ps = sparks.particles.FirstOrDefault(p => p != null);
        Require(ps != null, "Puppet particle system");
        playback.Evaluate(project, 5f / Fps);
        Require(!sparks.visible || ps.particleCount == 0, "No particles before they were spawned");
        playback.Evaluate(project, 20f / Fps);
        int count = ps.particleCount;
        Require(sparks.visible && count > 0, "Particles exist after the system spawned");
        Near(ps.transform.position, npcPositions[20], 2e-3f, "Child effect follows its NPC");
        playback.Evaluate(project, 28f / Fps);
        playback.Evaluate(project, 20f / Fps);
        Require(ps.particleCount == count, $"Particles are deterministic when scrubbing ({ps.particleCount} vs {count})");

        var muzzle = playback.FindPuppet(clip.id, muzzleTrack);
        Require(muzzle != null, "Muzzle puppet");
        var light = muzzle.lights.FirstOrDefault(l => l != null);
        Require(light != null, "Puppet light");
        playback.Evaluate(project, 14f / Fps);
        Require(light.enabled && light.gameObject.activeInHierarchy, "Light on at frame 14");
        Require(Mathf.Abs(light.intensity - 3f) < 0.01f, "Light intensity restored");
        playback.Evaluate(project, 22f / Fps);
        Require(!light.enabled || !light.gameObject.activeInHierarchy, "Light off at frame 22");
        playback.Evaluate(project, 40f / Fps);
        Require(!muzzle.visible && !sparks.visible, "Child effects disappear with their dead NPC");

        var bone = project.GetOrAddBone(clip.id, crateTrack, 0, "Crate", true);
        bone.position.Default = new Vector3(0f, 1f, 0f);
        playback.Evaluate(project, 50f / Fps);
        var crate = playback.FindPuppet(clip.id, crateTrack);
        Near(crate.nodes[0].position, cratePositions[50] + Vector3.up, 2e-3f, "Additive bone offset");
        project.bones.Remove(bone);
        playback.Evaluate(project, 50f / Fps);
        Near(crate.nodes[0].position, cratePositions[50], 2e-3f, "Removing the layer restores the recording");

        clip.start = 1f;
        clip.speed = 2f;
        clip.trimIn = 0.2f;
        playback.Evaluate(project, 1f + 0.15f);
        Near(npc.nodes[0].position, npcPositions[15], 2e-3f, "Clip start/speed/trim mapping");
        playback.Evaluate(project, 0.5f);
        Require(!npc.visible, "Nothing shows before the clip starts");
        clip.start = 0f; clip.speed = 1f; clip.trimIn = 0f;
        clip.hiddenTracks.Add(npcTrack);
        playback.Evaluate(project, 0.2f);
        Require(!npc.visible, "Hidden tracks stay hidden");
        clip.hiddenTracks.Clear();

        var pov = take.recording.tracks.Find(t => t.kind == FilmTrackKind.Camera);
        Require(playback.TryGetAttachment(project, new FilmAttachment { ownerId = clip.id, trackId = pov.id, node = 0 }, 0.5f, out var camPos, out _), "Attachment to the POV track");
        Near(camPos, Camera.main.transform.position, 1e-3f, "POV track position");

        var source = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        source.name = "PuppetSource";
        var setTemplate = FilmTemplates.CreateTemplate(source, "Capsule");
        Object.Destroy(source);
        var set = new FilmPuppetData { id = project.NewId("set"), name = "Capsule", sourceKey = "PuppetSource" };
        set.rootPosition.SetKey(0f, Vector3.zero);
        set.rootPosition.SetKey(1f, new Vector3(0f, 0f, 10f));
        project.puppets.Add(set);
        library.SetPuppetTemplate(set.id, setTemplate);
        playback.Sync(project);
        playback.Evaluate(project, 0.5f);
        var setPuppet = playback.FindPuppet(set.id, -1);
        Require(setPuppet != null && setPuppet.visible, "Animation set puppet");
        Near(setPuppet.nodes[0].position, set.rootPosition.Evaluate(0.5f), 1e-3f, "Animation set follows its keys");
        playback.Destroy();
        Pass();
    }


    IEnumerator SaveAndLoad()
    {
        currentCase = "save and load project";
        string folder = FilmProjectStore.UniqueFolder(work, "Save Test");
        project.name = "Save Test";
        var cam = new FilmCameraData { id = project.NewId("cam"), name = "Saved Cam" };
        cam.position.SetKey(0f, new Vector3(1f, 2f, 3f));
        project.cameras.Add(cam);
        string soundFolder = Path.Combine(folder, "sounds");
        Directory.CreateDirectory(soundFolder);
        WriteTone(Path.Combine(soundFolder, "music.wav"), 1.5f, 220f);
        project.sounds.Add(new FilmSoundClip { id = project.NewId("snd"), name = "music", file = "sounds/music.wav", start = 0.25f, fadeIn = 0.25f });
        FilmProjectStore.Save(project, folder, library, work);
        Require(File.Exists(Path.Combine(folder, "project.json")), "project.json written");
        Require(Directory.GetFiles(Path.Combine(folder, "recordings"), "*.gfrec").Length == 1, "Recording file written");
        Require(Directory.GetFiles(Path.Combine(folder, "recordings"), "*.gfasset").Length == 1, "Baked models written");
        FilmProjectStore.Save(project, folder, library, work);
        Require(Directory.Exists(Path.Combine(folder, "backups")) && Directory.GetFiles(Path.Combine(folder, "backups")).Length >= 1, "Backup kept on second save");
        Require(FilmProjectStore.LoadRecent(work).Contains(folder), "Recent list updated");
        Require(FilmProjectStore.ListProjects(work).Exists(p => p.folder == folder), "Project listed");

        var loadedLibrary = new FilmLibrary(host);
        var warnings = new List<string>();
        var loadedProject = FilmProjectStore.Load(folder, loadedLibrary, warnings);
        Require(loadedProject != null, "Project loads");
        Require(loadedProject.cameras.Count == project.cameras.Count && loadedProject.puppets.Count == 1, "Cameras and sets load");
        var loaded = loadedLibrary.Get("rec1");
        Require(loaded != null, "Recording loads. Warnings: " + string.Join("; ", warnings));
        Require(loaded.recording.FrameCount == take.recording.FrameCount, "Frame count after load");
        Require(loaded.recording.tracks.Count == take.recording.tracks.Count, "Track count after load");
        Require(loaded.templates.ContainsKey(npcTrack), "The dead NPC rebuilds from its saved model");
        Require(loaded.rebuiltFromBake > 0, "Baked models were used");
        Require(loaded.recording.audioClips.Count > 0 && loaded.recording.audioClips[0].data != null && loaded.recording.audioClips[0].data.Length > 1000, "Embedded audio samples load");
        Require(loadedLibrary.GetPuppetTemplate(loadedProject.puppets[0].id) != null, "Animation set model loads");

        var playback = new FilmPlayback(loadedLibrary);
        playback.Sync(loadedProject);
        yield return null;
        var loadedClip = loadedProject.clips[0];
        playback.Evaluate(loadedProject, 10f / Fps);
        var npc = playback.FindPuppet(loadedClip.id, npcTrack);
        Require(npc != null && npc.visible, "Rebuilt NPC visible");
        Near(npc.nodes[0].position, npcPositions[10], 2e-3f, "Rebuilt NPC position");
        var body = npc.renderers.First(r => r != null && r.name == "Body");
        var filter = body.GetComponent<MeshFilter>();
        Require(filter != null && filter.sharedMesh != null && filter.sharedMesh.vertexCount == 24, "Rebuilt body mesh");
        Require(body.sharedMaterial != null && body.sharedMaterial.color.r > 0.9f && body.sharedMaterial.color.g < 0.1f, "Rebuilt body is red at frame 10");
        playback.Evaluate(loadedProject, 20f / Fps);
        Require(body.sharedMaterial != null && body.sharedMaterial.color.g > 0.9f, "Rebuilt body turns green at frame 20");
        playback.Evaluate(loadedProject, 45f / Fps);
        Require(!npc.visible, "Rebuilt NPC is hidden after its death");
        playback.Destroy();
        library = loadedLibrary;
        project = loadedProject;
        projectFolder = folder;
        Pass();
    }

    private string projectFolder;

    private static void WriteTone(string path, float seconds, float hz)
    {
        const int rate = 48000;
        using var writer = new FilmWavWriter(path, rate, 2);
        int frames = Mathf.RoundToInt(seconds * rate);
        var buffer = new float[frames * 2];
        for (int i = 0; i < frames; i++)
        {
            float s = Mathf.Sin(i * hz * 2f * Mathf.PI / rate) * 0.5f;
            buffer[i * 2] = s;
            buffer[i * 2 + 1] = s * 0.5f;
        }
        writer.Write(buffer, buffer.Length);
    }


    void Audio()
    {
        currentCase = "audio wav and mixer";
        string wav = Path.Combine(work, "roundtrip.wav");
        WriteTone(wav, 0.5f, 440f);
        var data = FilmWavData.Load(wav);
        Require(data != null && data.channels == 2 && data.sampleRate == 48000, "WAV header round trip");
        Near(data.Sample(0.01, 0), Mathf.Sin(0.01f * 48000 * 440f * 2f * Mathf.PI / 48000) * 0.5f, 0.002f, "WAV sample round trip (left)");
        Near(data.Sample(0.01, 1), Mathf.Sin(0.01f * 48000 * 440f * 2f * Mathf.PI / 48000) * 0.25f, 0.002f, "WAV sample round trip (right)");

        project.render.audio = FilmAudioMode.SceneRemix;
        string mix = Path.Combine(work, "mix.wav");
        var result = FilmAudioMixer.Render(project, library, projectFolder, 0f, 2f, 48000,
            (float t, out Vector3 p, out Quaternion r) => { p = Vector3.zero; r = Quaternion.identity; }, mix);
        Require(result.hasAudio, "Mixer produced audio");
        Require(result.soundsMixed == 1, "Imported sound mixed, got " + result.soundsMixed);
        Require(result.eventsMixed >= 1, "Recorded sound event mixed, got " + result.eventsMixed);
        Require(result.peak > 0.05f && result.peak <= 1.0001f, "Mix peak in range: " + result.peak);
        var mixed = FilmWavData.Load(mix);
        Near(mixed.Length, 2f, 0.01f, "Mix duration");
        Require(Rms(mixed, 0.0, 0.15) < 1e-4f, "Silence before anything plays");
        Require(Rms(mixed, 0.18, 0.24) > 0.01f, "The recorded one-shot is audible at 0.17 s");
        Require(Rms(mixed, 1.0, 1.2) > 0.05f, "The imported sound is audible");
        Require(Rms(mixed, 0.26, 0.28) < Rms(mixed, 0.6, 0.62), "The fade-in ramps up");
        Pass();
    }

    private static float Rms(FilmWavData data, double from, double to)
    {
        double sum = 0;
        int n = 0;
        for (double t = from; t < to; t += 1.0 / data.sampleRate)
        {
            float s = data.Sample(t, 0);
            sum += s * s;
            n++;
        }
        return n == 0 ? 0f : (float)Math.Sqrt(sum / n);
    }


    private (FilmProject, FilmPlayback, FilmScene) ColorScene()
    {
        var top = GameObject.CreatePrimitive(PrimitiveType.Quad);
        top.transform.SetPositionAndRotation(new Vector3(0f, 1003f, 10f), Quaternion.identity);
        top.transform.localScale = new Vector3(40f, 6f, 1f);
        top.GetComponent<Renderer>().sharedMaterial = red;
        var bottom = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bottom.transform.SetPositionAndRotation(new Vector3(0f, 997f, 10f), Quaternion.identity);
        bottom.transform.localScale = new Vector3(40f, 6f, 1f);
        bottom.GetComponent<Renderer>().sharedMaterial = blue;

        var p = new FilmProject { name = "Export Test", duration = 1f };
        var cam = new FilmCameraData { id = p.NewId("cam"), name = "Export Cam" };
        cam.position.Default = new Vector3(0f, 1000f, 0f);
        cam.fov.defaultValue = 60f;
        p.cameras.Add(cam);
        p.shots.Add(new FilmShot { id = p.NewId("shot"), cameraId = cam.id, start = 0f, duration = 1f });
        p.render.width = 160;
        p.render.height = 90;
        p.render.fps = 10;
        p.render.includeOverlays = false;
        p.effects.letterbox.defaultValue = 0f;
        p.effects.vignette.defaultValue = 0f;
        var playback = new FilmPlayback(library);
        playback.Sync(p);
        var scene = new FilmScene(host, playback);
        scene.Create();
        return (p, playback, scene);
    }

    IEnumerator Export()
    {
        currentCase = "ffmpeg export orientation";
        if (string.IsNullOrEmpty(ffmpeg) || !File.Exists(ffmpeg))
        {
            Debug.LogWarning("[FilmTest] FFmpeg not supplied; skipping FFmpeg export.");
            yield break;
        }
        var encoders = FilmFfmpeg.Encoders(ffmpeg);
        Require(encoders.Contains("libx264"), "This FFmpeg build lacks libx264");
        var (p, playback, scene) = ColorScene();
        File.Copy(Path.Combine(projectFolder, "sounds", "music.wav"), Path.Combine(work, "music.wav"), true);
        p.sounds.Add(new FilmSoundClip { id = p.NewId("snd"), name = "music", file = Path.Combine(work, "music.wav") });
        p.render.audio = FilmAudioMode.SceneRemix;
        foreach (var preset in new[] { FilmExportPresets.Mp4H264, FilmExportPresets.MkvLossless, FilmExportPresets.MovProRes, FilmExportPresets.Gif })
        {
            currentCase = "ffmpeg export " + preset;
            p.render.preset = preset;
            string output = Path.Combine(work, "export-" + preset + FilmExportPresets.Extension(preset));
            var job = new FilmExportJob(new FilmExportRequest
            {
                project = p, library = library, playback = playback, scene = scene, host = host,
                projectFolder = work, ffmpegPath = ffmpeg, outputPath = output
            });
            Require(job.Begin(), "Export failed to start: " + job.Error + "\n" + string.Join("\n", job.Log));
            var watch = Stopwatch.StartNew();
            while (job.Step())
            {
                if (watch.Elapsed.TotalSeconds > 60) throw new Exception("Export timed out");
                yield return null;
            }
            for (int i = 0; i < 600 && !job.Done && !job.Failed; i++) yield return null;
            Require(job.Done && !job.Failed, $"Export {preset} failed: {job.Error}\n{string.Join("\n", job.Log)}\nArgs: {job.Arguments}");
            Require(job.FramesRendered == 10, "Rendered 10 frames, got " + job.FramesRendered);
            Require(File.Exists(output) && new FileInfo(output).Length > 100, "Output file exists: " + output);

            string probe = FilmFfmpeg.Run(ffmpeg, "-hide_banner -i " + FilmFfmpeg.Quote(output), 20000);
            Require(probe.Contains("160x90"), "Output is 160x90: " + probe);
            if (FilmExportPresets.SupportsAudio(preset)) Require(probe.Contains("Audio:"), "Output has an audio stream: " + probe);

            string raw = Path.Combine(work, "frame-" + preset + ".rgb");
            FilmFfmpeg.Run(ffmpeg, $"-hide_banner -loglevel error -y -i {FilmFfmpeg.Quote(output)} -frames:v 1 -f rawvideo -pix_fmt rgb24 {FilmFfmpeg.Quote(raw)}", 20000);
            var bytes = File.ReadAllBytes(raw);
            Require(bytes.Length == 160 * 90 * 3, "Decoded first frame size " + bytes.Length);
            var topPixel = Pixel(bytes, 80, 10);
            var bottomPixel = Pixel(bytes, 80, 80);
            Require(topPixel.r > 150 && topPixel.b < 100, $"Top of the frame must be red (not flipped), got {topPixel}");
            Require(bottomPixel.b > 150 && bottomPixel.r < 100, $"Bottom of the frame must be blue (not flipped), got {bottomPixel}");
            Pass();
        }

        currentCase = "still image";
        string still = FilmExportJob.RenderStill(new FilmExportRequest { project = p, library = library, playback = playback, scene = scene, host = host, projectFolder = work }, 0.5f, Path.Combine(work, "still.png"));
        Require(File.Exists(still), "Still written");
        var texture = new Texture2D(2, 2);
        Require(texture.LoadImage(File.ReadAllBytes(still)), "Still decodes");
        Require(texture.GetPixel(80, texture.height - 10).r > 0.6f && texture.GetPixel(80, 10).b > 0.6f, "Still orientation");
        Pass();
        scene.Destroy();
        playback.Destroy();
    }

    private static Color32 Pixel(byte[] rgb, int x, int y)
    {
        int i = (y * 160 + x) * 3;
        return new Color32(rgb[i], rgb[i + 1], rgb[i + 2], 255);
    }

    IEnumerator InternalPngExport()
    {
        currentCase = "png export without ffmpeg";
        var (p, playback, scene) = ColorScene();
        p.render.preset = FilmExportPresets.PngSequence;
        p.render.audio = FilmAudioMode.Off;
        string output = Path.Combine(work, "png", "frame_%05d.png");
        var job = new FilmExportJob(new FilmExportRequest { project = p, library = library, playback = playback, scene = scene, host = host, projectFolder = work, ffmpegPath = null, outputPath = output });
        Require(job.Begin(), "PNG export failed to start: " + job.Error);
        while (job.Step()) yield return null;
        for (int i = 0; i < 300 && !job.Done && !job.Failed; i++) yield return null;
        Require(job.Done && !job.Failed, "PNG export failed: " + job.Error);
        var files = Directory.GetFiles(Path.Combine(work, "png"), "*.png");
        Require(files.Length == 10, "Expected 10 PNG frames, got " + files.Length);
        var texture = new Texture2D(2, 2);
        texture.LoadImage(File.ReadAllBytes(files.OrderBy(f => f).First()));
        Require(texture.width == 160 && texture.height == 90, "PNG size");
        Require(texture.GetPixel(80, 80).r > 0.6f && texture.GetPixel(80, 10).b > 0.6f, "PNG orientation (top red, bottom blue)");
        scene.Destroy();
        playback.Destroy();
        Pass();
    }


    IEnumerator EditorUi()
    {
        currentCase = "editor ui";
        var controller = FilmmakerController.Create(host);
        controller.ConfiguredFfmpeg = ffmpeg ?? "";
        controller.Open();
        Require(controller.Mode == FilmMode.Editor, "Editor opens on desktop");
        FilmFileDialog.Responder = (kind, title) => null;
        float repaintDeadline = Time.realtimeSinceStartup + 10f;
        while (controller.UI.RepaintCount == 0 && Time.realtimeSinceStartup < repaintDeadline)
            yield return null;
        Require(controller.UI.RepaintCount > 0, "The editor never received its first repaint");
        Require(controller.UI.viewport.HintVisible, "An empty project shows the getting-started hint");

        var bridge = new FilmMcpBridge(work);
        string request = Path.Combine(work, Guid.NewGuid().ToString("N") + ".request");
        File.WriteAllText(request, new JObject { ["command"] = "camera", ["name"] = "Wide",
            ["expires"] = DateTimeOffset.UtcNow.AddSeconds(10).ToUnixTimeMilliseconds() }.ToString());
        bridge.Poll(controller);
        string cameraId = (string)JObject.Parse(File.ReadAllText(Path.ChangeExtension(request, "reply")))["result"]["id"];
        FilmMcpBridge.Execute(controller, new JObject { ["command"] = "key", ["cameraId"] = cameraId,
            ["time"] = 2, ["x"] = 1, ["y"] = 2, ["z"] = 3, ["pitch"] = 0, ["yaw"] = 90, ["roll"] = 0, ["fov"] = 55 });
        Require(controller.Project.FindCamera(cameraId).position.Evaluate(2) == new Vector3(1, 2, 3), "MCP camera key");
        var shotRequest = new JObject { ["command"] = "shot", ["cameraId"] = cameraId, ["start"] = 30, ["duration"] = 2 };
        FilmMcpBridge.Execute(controller, shotRequest);
        Require(controller.Project.ShotAt(31)?.cameraId == cameraId && controller.Project.duration == 32, "MCP shot timing");
        FilmMcpBridge.Execute(controller, new JObject { ["command"] = "undo" });
        Require(controller.Project.shots.Count == 0 && controller.Project.duration == 30, "MCP undo");
        shotRequest["cameraId"] = "missing";
        bool rejected = false;
        try { FilmMcpBridge.Execute(controller, shotRequest); }
        catch (ArgumentException) { rejected = true; }
        Require(rejected && controller.CanRedo, "MCP rejects invalid edits before recording undo");
        controller.NewProject();

        controller.Project.record.countdownSeconds = 0;
        controller.Project.record.recordLiveMix = false;
        var mover = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        mover.name = "UiMover";
        mover.AddComponent<Rigidbody>().isKinematic = true;
        controller.StartRecording();
        Require(controller.Mode == FilmMode.Recording, "Recording started");
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed.TotalSeconds < 1.0)
        {
            mover.transform.position = new Vector3((float)watch.Elapsed.TotalSeconds, 0f, 3f);
            yield return null;
        }
        controller.StopRecording();
        Object.Destroy(mover);
        Require(controller.Mode == FilmMode.Editor, "Back in the editor after recording");
        var p = controller.Project;
        Require(p.recordings.Count == 1 && p.clips.Count == 1, "Take added as a recording and clip");
        Require(p.cameras.Exists(c => c.name == "Player View") && p.shots.Count == 1, "First take creates a player-view camera and shot");
        Require(controller.Library.Get(p.recordings[0].id).recording.tracks.Exists(t => t.label == "UiMover"), "UI take recorded the moving object");
        for (int i = 0; i < 3; i++) yield return null;
        Require(!controller.UI.viewport.HintVisible, "The hint goes away once the project has content");

        controller.RecordUndo("Add Light");
        controller.AddLight(LightType.Spot);
        int lights = controller.Project.lights.Count;
        controller.Undo();
        Require(controller.Project.lights.Count == lights - 1, "Undo removes the light");
        controller.Redo();
        Require(controller.Project.lights.Count == lights, "Redo restores the light");

        var ui = controller.UI;
        var tabField = typeof(FilmEditorUI).GetField("tab", BindingFlags.NonPublic | BindingFlags.Instance);
        var tabType = tabField.FieldType;
        var selections = new List<FilmSelection>
        {
            default,
            FilmSelection.Of(FilmSelectionKind.Camera, controller.Project.cameras[0].id),
            FilmSelection.Of(FilmSelectionKind.Light, controller.Project.lights[0].id),
            FilmSelection.Of(FilmSelectionKind.Clip, controller.Project.clips[0].id),
            FilmSelection.Of(FilmSelectionKind.Shot, controller.Project.shots[0].id),
            FilmSelection.Of(FilmSelectionKind.Effects, "fx"),
            FilmSelection.Of(FilmSelectionKind.Environment, "env"),
            FilmSelection.Of(FilmSelectionKind.Recording, controller.Project.recordings[0].id),
            FilmSelection.Of(FilmSelectionKind.Title, controller.AddTitle().id),
        };
        var recTrack = controller.Library.Get(controller.Project.recordings[0].id).recording.tracks.Find(t => t.label == "UiMover");
        selections.Add(FilmSelection.Of(FilmSelectionKind.Track, controller.Project.clips[0].id, recTrack.id));
        selections.Add(FilmSelection.Of(FilmSelectionKind.Node, controller.Project.clips[0].id, recTrack.id, 0));
        foreach (var tabName in new[] { "Clips", "Graph", "Render", "Project", "Help" })
        {
            tabField.SetValue(ui, Enum.Parse(tabType, tabName));
            foreach (var selection in selections)
            {
                ui.Select(selection);
                if (selection.kind == FilmSelectionKind.Camera) ui.KeySelection();
                for (int i = 0; i < 2; i++) yield return null;
            }
        }
        ui.Select(selections[1]);
        Require(controller.Project.cameras[0].position.IsAnimated, "K keyed the camera");
        Require(ui.timeline.Channels.Count > 3, "Graph editor lists the camera channels");
        controller.Seek(0.5f);
        controller.SetPlaying(true);
        for (int i = 0; i < 10; i++) yield return null;
        controller.SetPlaying(false);
        Require(controller.Playhead > 0.5f, "Playback advances the playhead");

        currentCase = "editor viewport shows the picture";
        var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
        wall.name = "ViewportWall";
        wall.transform.SetPositionAndRotation(new Vector3(0f, 2000f, 5f), Quaternion.identity);
        wall.transform.localScale = new Vector3(100f, 100f, 1f);
        wall.GetComponent<Renderer>().sharedMaterial = green;
        ui.Select(default);
        ui.hideUI = false;
        controller.ViewMode = FilmViewMode.Work;
        controller.Project.view.workCameraPosition = new Vector3(0f, 2000f, 0f);
        controller.Project.view.workCameraEuler = Vector3.zero;
        controller.ShowGizmos = false;
        for (int i = 0; i < 5; i++) yield return null;
        yield return new WaitForEndOfFrame();
        var screen = ScreenCapture.CaptureScreenshotAsTexture();
        var frame = ui.viewport.Frame;
        Require(frame.width > 50 && frame.height > 50, "Viewport frame has a size: " + frame);
        var sample = screen.GetPixel(Mathf.RoundToInt(frame.x + frame.width * 0.25f), screen.height - Mathf.RoundToInt(frame.y + frame.height * 0.25f));
        Require(sample.g > 0.6f && sample.r < 0.4f && sample.b < 0.4f, $"The viewport should show the green wall the work camera looks at, got {sample} in {frame} ({screen.width}x{screen.height})");
        var outside = screen.GetPixel(Mathf.RoundToInt(frame.x + frame.width * 0.25f), screen.height - Mathf.RoundToInt(frame.yMax + 40f));
        Require(outside.g < 0.5f, "The editor panels still cover the area outside the viewport");
        Object.Destroy(screen);
        Object.Destroy(wall);
        controller.ShowGizmos = true;
        Pass();
        currentCase = "editor ui";

        var fit =FilmViewportView.FitAspect(new Rect(0, 0, 1000, 1000), 16f / 9f);
        Require(Mathf.Approximately(fit.width, 1000f) && Mathf.Abs(fit.height - 563f) <= 1f && Mathf.Abs(fit.y - 219f) <= 1f, "FitAspect letterboxes: " + fit);
        var normalized = FilmViewportView.ToNormalizedViewport(new Rect(100, 50, 400, 300), 1000, 1000);
        Require(Mathf.Approximately(normalized.y, 0.65f) && Mathf.Approximately(normalized.height, 0.3f), "Viewport y flip: " + normalized);
        var a = new Vector2(-10, 5); var b = new Vector2(10, 5);
        Require(FilmGL.ClipSegment(ref a, ref b, new Rect(0, 0, 4, 10)) && Mathf.Approximately(a.x, 0f) && Mathf.Approximately(b.x, 4f), "Line clipping");

        yield return UiClicks(controller);
        yield return AnimationSets(controller);
        yield return ViewportGizmo(controller);
        yield return BonePicking(controller);
        yield return SoundImports(controller);
        yield return NativeDialogs(controller);
        yield return MapTrack(controller);
        yield return YouTubeUpload(controller);
        yield return GibTake(controller);
        yield return SpecialSets(controller);
        yield return VrRecording(controller);
        yield return VoiceRecording(controller);

        currentCase = "export size validation";
        Require(FilmGui.EvenSize(1) == FilmExportJob.MinRenderSize && FilmGui.EvenSize(1921) == 1920 && FilmGui.EvenSize(99999) == 8192, "EvenSize clamps and rounds");
        int keepWidth = controller.Project.render.width;
        controller.Project.render.width = 16;
        controller.StartExport();
        Require(controller.Mode == FilmMode.Editor, "A 16 pixel wide export must not start");
        Require(controller.LastMessage.Contains("Render size"), "The refusal says why: " + controller.LastMessage);
        controller.Project.render.width = keepWidth;
        Pass();
        currentCase = "editor ui";

        Require(controller.SaveProjectAs("UI Test"), "Save As");
        string folder = controller.ProjectFolder;
        Require(File.Exists(Path.Combine(folder, "project.json")), "UI project saved");
        controller.NewProject();
        Require(controller.Project.clips.Count == 0, "New project is empty");
        Require(controller.OpenProject(folder), "Reopen project");
        Require(controller.Project.clips.Count == 1 && controller.Project.lights.Count == lights, "Reopened project contents");
        for (int i = 0; i < 5; i++) yield return null;
        Require(controller.Playback.PuppetCount > 0, "Reopened take rebuilds puppets");
        var reopenedSet = controller.Project.puppets.Find(s => s.name == "Dancer");
        Require(reopenedSet != null && reopenedSet.motions.Count == 2 && controller.Project.bones.Exists(b => b.ownerId == reopenedSet.id && b.additive), "Animation sets keep their animations and pose");
        var reopenedPuppet = controller.Playback.FindPuppet(reopenedSet.id, -1);
        Require(reopenedPuppet != null, "Reopened animation set has its model");
        controller.Seek(0.25f);
        controller.Evaluate();
        Near(Mathf.DeltaAngle(0f, reopenedPuppet.root.transform.Find("Body/Arm").localEulerAngles.z), 22.5f + 10f, 2f, "Reopened animation set plays its animation with its pose");

        controller.Project.render.width = 128;
        controller.Project.render.height = 72;
        controller.Project.render.fps = 10;
        controller.Project.render.rangeStart = 0f;
        controller.Project.render.rangeEnd = 0.5f;
        controller.Project.render.audio = FilmAudioMode.Off;
        controller.Project.render.openFolderWhenDone = false;
        controller.StartExport();
        Require(controller.Mode == FilmMode.Exporting, "Export mode");
        watch.Restart();
        while (controller.Mode == FilmMode.Exporting && watch.Elapsed.TotalSeconds < 60) yield return null;
        Require(controller.Mode == FilmMode.Editor, "Export returns to the editor");
        Require(Directory.GetFiles(Path.Combine(folder, "renders"), "*", SearchOption.AllDirectories).Length > 0, "Controller export wrote output");
        Require(controller.LastRender != null && controller.UI.RenderDoneOpen && controller.Preview != null, "The render-done window opens with a preview");
        if (!string.IsNullOrEmpty(ffmpeg))
        {
            currentCase = "render preview plays the movie";
            var preview = controller.Preview;
            Require(preview.State == FilmVideoPreview.PreviewState.Loading, "The preview loads before it plays");
            yield return WaitFor(() => preview.State != FilmVideoPreview.PreviewState.Loading, 15f, "the movie preview to be ready");
            Require(preview.State == FilmVideoPreview.PreviewState.Playing, "The prepared movie plays: " + preview.State + " " + preview.Error);
            Require(preview.Length > 0.3 && preview.Texture != null && preview.Texture.width == 128, $"It has the movie's length and picture ({preview.Length}s, {preview.Texture?.width})");
            double t0 = preview.Time;
            yield return new WaitForSecondsRealtime(0.25f);
            Require(Math.Abs(preview.Time - t0) > 0.05, "The preview advances even with the world frozen");
            preview.Pause();
            Require(preview.State == FilmVideoPreview.PreviewState.Paused, "Pause");
            for (int i = 0; i < 3; i++) yield return null;
            Pass();
            currentCase = "editor ui";
        }
        controller.UI.RenderDoneAction("close");

        controller.Close();
        Require(controller.Mode == FilmMode.Closed, "Editor closes");
        Object.Destroy(controller.gameObject);
        yield return null;
        Pass();
    }



    private const string RedMap = FilmDefaultHost.ScenePrefix + "Assets/FilmMapRed.unity";
    private const string BlueMap = FilmDefaultHost.ScenePrefix + "Assets/FilmMapBlue.unity";
    private const string PlainMap = FilmDefaultHost.ScenePrefix + "Assets/FilmMapPlain.unity";

    private static Color ProbeColour(Vector3 position)
    {
        LightProbes.GetInterpolatedProbe(position, null, out var sh);
        var colours = new Color[1];
        sh.Evaluate(new[] { Vector3.up }, colours);
        return colours[0];
    }

    private static bool Dominant(Color c, int channel)
    {
        float r = c.r, g = c.g, b = c.b;
        switch (channel)
        {
            case 0: return r > 0.05f && r > g * 2f && r > b * 2f;
            case 1: return g > 0.05f && g > r * 2f && g > b * 2f;
            default: return b > 0.05f && b > r * 2f && b > g * 2f;
        }
    }

    private static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f;

    private static UnityEngine.SceneManagement.Scene SceneNamed(string name) => UnityEngine.SceneManagement.SceneManager.GetSceneByName(name);

    private IEnumerator WaitFor(Func<bool> condition, float seconds, string what)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.Elapsed.TotalSeconds > seconds) throw new Exception("Timed out waiting for " + what);
            yield return null;
        }
    }

    private static IEnumerator Await(System.Threading.Tasks.Task task, float seconds = 20f)
    {
        var watch = Stopwatch.StartNew();
        while (!task.IsCompleted)
        {
            if (watch.Elapsed.TotalSeconds > seconds) throw new Exception("Timed out waiting for a task");
            yield return null;
        }
        if (task.IsFaulted) throw task.Exception.GetBaseException();
    }

    IEnumerator MapLoading()
    {
        currentCase = "maps load cached, lighting follows the map";
        host.BaseEnvironment.Add(baseFloor);
        var baseScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var baseAmbient = RenderSettings.ambientLight;
        var baseSky = RenderSettings.skybox;
        var baseProbe = ProbeColour(new Vector3(0f, 1f, 0f));
        Require(Dominant(baseProbe, 1), "The test scene's own baked probes are green (did the probe bake run?): " + baseProbe);

        var loader = new FilmMapLoader(host);
        var listed = new List<FilmMapInfo>();
        loader.List(listed);
        Require(listed.Count == 3 && listed.Exists(m => m.id == RedMap) && listed.Exists(m => m.id == BlueMap) && listed.Exists(m => m.id == PlainMap),
            "The game's build scenes are listed, minus the one you are in: " + string.Join(", ", listed.Select(m => m.id)));
        Require(listed.All(m => m.group == "Scenes" && m.title.StartsWith("FilmMap")), "Listed maps have titles and a group");

        int loads = 0;
        UnityEngine.Events.UnityAction<UnityEngine.SceneManagement.Scene, UnityEngine.SceneManagement.LoadSceneMode> counter = (s, m) => loads++;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += counter;
        try
        {
            Require(!loader.Request(RedMap), "A map that is not loaded starts loading");
            Require(loader.IsQueued(RedMap), "It is queued");
            yield return WaitFor(() => loader.IsLoaded(RedMap), 20f, "the red map to load");
            var redScene = SceneNamed("FilmMapRed");
            Require(redScene.isLoaded, "The red map's scene is loaded");
            Require(redScene.GetRootGameObjects().All(r => !r.activeSelf), "A freshly loaded map stays hidden until it shows");
            Require(UnityEngine.SceneManagement.SceneManager.GetActiveScene() == baseScene, "Loading does not take over the active scene");
            Require(baseFloor.activeSelf, "The base world still shows while a map loads");
            Require(Dominant(ProbeColour(new Vector3(0f, 1f, 0f)), 1), "The hidden map's probes don't mix into the base world");

            Require(loader.Show(RedMap), "Show the red map");
            Require(UnityEngine.SceneManagement.SceneManager.GetActiveScene() == redScene, "The shown map is the active scene");
            Require(Near(RenderSettings.ambientLight, Color.red), "Ambient light is the red map's: " + RenderSettings.ambientLight);
            Require(RenderSettings.fog && Near(RenderSettings.fogColor, Color.red), "Fog is the red map's");
            Require(!baseFloor.activeSelf, "The base world's scenery hides while another map shows");
            Require(redScene.GetRootGameObjects().All(r => r.activeSelf), "The shown map's objects are on");
            var redProbes = FilmMapLoader.ProbesOf(redScene);
            Require(redProbes != null && redProbes.count == 27, "The red map has its 27 baked probes: " + (redProbes == null ? "none" : redProbes.count.ToString()));
            Require(LightmapSettings.lightProbes == redProbes, "The red map's own probes are in use");
            Require(Dominant(ProbeColour(new Vector3(200f, 1f, 0f)), 0), "Objects in the red map are lit red by its probes: " + ProbeColour(new Vector3(200f, 1f, 0f)));

            LightProbes.Tetrahedralize();
            yield return new WaitForEndOfFrame();
            yield return null;
            Require(LightmapSettings.lightProbes == redProbes, "The map's probes come back after a full re-tetrahedralization");
            Require(Dominant(ProbeColour(new Vector3(200f, 1f, 0f)), 0), "Still lit red after re-tetrahedralization");
            for (int i = 0; i < 5; i++) yield return null;
            int assignments = loader.ProbeAssignments;
            for (int i = 0; i < 30; i++) yield return null;
            Require(loader.ProbeAssignments == assignments, "Keeping the probes doesn't reassign them every frame");

            loader.Request(BlueMap);
            yield return WaitFor(() => loader.IsLoaded(BlueMap), 20f, "the blue map to load");
            Require(UnityEngine.SceneManagement.SceneManager.GetActiveScene() == redScene && redScene.GetRootGameObjects().All(r => r.activeSelf),
                "Loading another map in the background leaves the shown one as it was");
            Require(LightmapSettings.lightProbes == redProbes, "and keeps its probes");
            Require(loader.Show(BlueMap), "Show the blue map");
            Require(Near(RenderSettings.ambientLight, Color.blue), "Ambient light is the blue map's");
            Require(RenderSettings.skybox != null && RenderSettings.skybox.name == "FilmBlueSky", "A map's Skybox component becomes the sky: " + RenderSettings.skybox);
            Require(redScene.GetRootGameObjects().All(r => !r.activeSelf), "The red map hides again");
            Require(Dominant(ProbeColour(new Vector3(300f, 1f, 0f)), 2), "The blue map lights with its own probes");
            Require(loader.Get(BlueMap).TryGetSpawn(out var spawn, out _) && Mathf.Abs(spawn.x - 300f) < 3f && spawn.y > 0f && spawn.y < 2.5f,
                "A scene without a start gets one on its floor: " + spawn);

            loader.Request(PlainMap);
            yield return WaitFor(() => loader.IsLoaded(PlainMap), 20f, "the plain map to load");
            Require(loader.Show(PlainMap), "Show a map with no baked probes");
            Require(FilmMapLoader.ProbesOf(SceneNamed("FilmMapPlain")) == null, "The plain map has no probes");
            Require(LightmapSettings.lightProbes == null || LightmapSettings.lightProbes.count == 0, "No other map's probes light a map that has none");
            yield return new WaitForEndOfFrame();

            int loadsBefore = loads;
            var watch = Stopwatch.StartNew();
            Require(loader.Show(RedMap), "Cut back to the red map");
            Require(watch.ElapsedMilliseconds < 500 && loads == loadsBefore, "A cached map shows at once, without loading again");
            Require(Near(RenderSettings.ambientLight, Color.red) && LightmapSettings.lightProbes == redProbes, "and brings its lighting back");

            Require(loader.Show(FilmMapLoader.BaseId), "Back to the base world");
            Require(UnityEngine.SceneManagement.SceneManager.GetActiveScene() == baseScene, "The base scene is active again");
            Require(Near(RenderSettings.ambientLight, baseAmbient) && RenderSettings.skybox == baseSky, "The base world's ambient and sky are back");
            Require(baseFloor.activeSelf, "The base world's scenery shows again");
            yield return new WaitForEndOfFrame();
            Require(Dominant(ProbeColour(new Vector3(0f, 1f, 0f)), 1), "The base world is lit by its own probes again: " + ProbeColour(new Vector3(0f, 1f, 0f)));

            Require(!loader.Request(FilmDefaultHost.ScenePrefix + "Assets/Nope.unity"), "Unknown map");
            yield return WaitFor(() => loader.ErrorFor(FilmDefaultHost.ScenePrefix + "Assets/Nope.unity") != null, 5f, "the unknown map to fail");

            yield return Await(loader.UnloadAll());
            Require(UnityEngine.SceneManagement.SceneManager.sceneCount == 1, "Unloading leaves only the base scene");
            Require(loader.CachedCount == 0, "The cache is empty");
            yield return new WaitForEndOfFrame();
            Require(Dominant(ProbeColour(new Vector3(0f, 1f, 0f)), 1), "Unity's own probes are back after unloading: " + ProbeColour(new Vector3(0f, 1f, 0f)));
        }
        finally
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= counter;
            loader.Dispose();
        }
        Pass();
    }

    IEnumerator MapTrack(FilmmakerController controller)
    {
        currentCase = "map track, export across maps, render preview";
        var c = controller;
        var p = c.Project;
        var ui = c.UI;
        ui.OpenMaps(1f, true);
        Require(ui.MapsOpen, "Maps window opens");
        Require(ui.ListedMaps.Count == 3, "Maps window lists the scenes");
        for (int i = 0; i < 3; i++) yield return null;
        ui.ChooseMap(RedMap, "FilmMapRed");
        Require(!ui.MapsOpen, "Picking a map closes the window");
        var redCue = p.mapCues.Find(m => m.mapId == RedMap);
        Require(redCue != null && Mathf.Abs(redCue.start - 1f) < 0.01f, "Picking adds a map change at 1s");
        Require(ui.selection.Is(FilmSelectionKind.MapCue, redCue.id), "and selects it");
        var blueCue = c.AddMapCue(2f, BlueMap, "FilmMapBlue");
        p.duration = Mathf.Max(p.duration, 3f);
        Require(p.MapAt(0.5f) == "" && p.MapAt(1.5f) == RedMap && p.MapAt(2.5f) == BlueMap, "The Map track says which map shows when");
        foreach (var kind in new[] { "", redCue.id })
        {
            ui.Select(FilmSelection.Of(FilmSelectionKind.MapCue, kind));
            for (int i = 0; i < 2; i++) yield return null;
        }

        c.Seek(0.5f);
        yield return null;
        Require(c.Maps.ActiveId == "", "Before the first change the base world shows");
        c.Seek(1.5f);
        yield return WaitFor(() => c.Maps.ActiveId == RedMap, 20f, "the red map to show at 1.5s");
        Require(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "FilmMapRed" && Near(RenderSettings.ambientLight, Color.red), "The red map and its lighting show");
        Require(!baseFloor.activeSelf, "The base scenery hides");
        c.Seek(2.5f);
        yield return WaitFor(() => c.Maps.ActiveId == BlueMap, 20f, "the blue map to show at 2.5s");
        c.Seek(1.5f);
        c.Evaluate();
        Require(c.Maps.ActiveId == RedMap, "Scrubbing back cuts to the cached map at once");
        c.Seek(0.2f);
        c.Evaluate();
        Require(c.Maps.ActiveId == "" && baseFloor.activeSelf, "Scrubbing to the start shows the base world");

        ui.Select(FilmSelection.Of(FilmSelectionKind.MapCue, blueCue.id));
        ui.DeleteSelection();
        Require(c.Project.mapCues.Count == 1, "Delete removes the map change");
        c.Undo();
        p = c.Project;
        Require(p.mapCues.Count == 2, "Undo restores it");

        yield return Await(c.Maps.Unload(RedMap));
        Require(!c.Maps.IsLoaded(RedMap), "Red map unloaded");
        var render = p.render;
        var keep = FilmJson.Clone(render);
        render.width = 160;
        render.height = 90;
        render.fps = 10;
        render.rangeStart = 0.5f;
        render.rangeEnd = 1.6f;
        render.preset = FilmExportPresets.PngSequence;
        render.audio = FilmAudioMode.Off;
        render.includeOverlays = false;
        render.motionBlurSamples = 1;
        render.supersample = 1;
        string output = Path.Combine(work, "map-export");
        render.outputFolder = output;
        var shot = new FilmShot { id = p.NewId("shot"), name = "Map shot", start = 0.4f, duration = 5f, cameraId = "" };
        p.shots.Add(shot);
        p.view.workCameraPosition = new Vector3(200f, 1.5f, -4f);
        p.view.workCameraEuler = new Vector3(5f, 0f, 0f);
        c.StartExport();
        Require(c.Mode == FilmMode.Exporting, "Export started: " + c.LastMessage);
        bool sawWait = false;
        var watch = Stopwatch.StartNew();
        while (c.Mode == FilmMode.Exporting && watch.Elapsed.TotalSeconds < 60)
        {
            if (c.Export?.WaitingForMap != null) sawWait = true;
            yield return null;
        }
        Require(c.Mode == FilmMode.Editor, "Export finished: " + c.LastMessage);
        Require(c.Export != null && c.Export.Done, "Export succeeded: " + c.Export?.Status);
        var frames = Directory.GetFiles(output, "*.png", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
        Require(frames.Length == 11, "11 frames rendered: " + frames.Length);
        Color Centre(string file)
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(file));
            var col = tex.GetPixel(tex.width / 2, tex.height / 2);
            Object.Destroy(tex);
            return col;
        }
        var before = Centre(frames[1]);
        var after = Centre(frames[8]);
        Require(!Dominant(before, 0), "Before the cut the red map isn't in the picture: " + before);
        Require(Dominant(after, 0), "After the cut the export shows the red map: " + after);
        Debug.Log($"[FilmTest] map export waited for a map: {sawWait}");

        Require(c.LastRender != null && c.LastRender.frames == 11, "The finished render is kept");
        Require(ui.RenderDoneOpen, "A finished render opens the render-done window");
        Require(c.Preview != null, "with a preview");
        yield return WaitFor(() => c.Preview.State != FilmVideoPreview.PreviewState.Loading, 5f, "the image-sequence preview");
        Require(c.Preview.State == FilmVideoPreview.PreviewState.Still && c.Preview.Texture != null, "An image sequence previews its first frame: " + c.Preview.State + " " + c.Preview.Error);
        for (int i = 0; i < 3; i++) yield return null;
        ui.RenderDoneAction("rerender");
        Require(!ui.RenderDoneOpen && c.Preview == null, "Re-render closes the window and the preview");
        var tab = typeof(FilmEditorUI).GetField("tab", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(ui).ToString();
        Require(tab == "Render", "Re-render opens the render settings: " + tab);
        ui.ShowRenderDone();
        Require(ui.RenderDoneOpen && c.Preview != null, "File > Last Render opens it again");
        ui.RenderDoneAction("close");
        Require(!ui.RenderDoneOpen && c.Preview == null, "Close closes it");

        p.shots.Remove(shot);
        p.mapCues.Clear();
        p.startMapId = "";
        p.render = keep;
        c.Evaluate();
        yield return Await(c.Maps.UnloadAll());
        Require(UnityEngine.SceneManagement.SceneManager.sceneCount == 1, "Maps unloaded after the map test");
        Require(baseFloor.activeSelf, "Base scenery back");
        Pass();
        currentCase = "editor ui";
    }

    private sealed class FakeGoogle : IDisposable
    {
        public readonly int Port;
        private readonly System.Net.Sockets.TcpListener listener;
        private readonly System.Threading.Thread thread;
        private volatile bool stopping;
        private readonly object gate = new object();
        public readonly List<Dictionary<string, string>> TokenRequests = new List<Dictionary<string, string>>();
        public readonly List<string> Revoked = new List<string>();
        public readonly List<string> UploadAuth = new List<string>();
        public readonly MemoryStream Received = new MemoryStream();
        public string Metadata = "";
        public string DeclaredLength = "";
        public string DeclaredType = "";
        public int Chunks, StatusQueries, Failures, StartAttempts;
        public bool RejectFirstStart = true;
        public string Error;

        public FakeGoogle()
        {
            listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            Port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            thread = new System.Threading.Thread(Serve) { IsBackground = true, Name = "Fake Google" };
            thread.Start();
        }

        public string Url(string path) => "http://127.0.0.1:" + Port + path;

        private void Serve()
        {
            while (!stopping)
            {
                System.Net.Sockets.TcpClient client;
                try { client = listener.AcceptTcpClient(); }
                catch (Exception) { return; }
                try
                {
                    using (client)
                    using (var stream = client.GetStream())
                        Handle(stream);
                }
                catch (Exception e) { lock (gate) Error ??= e.ToString(); }
            }
        }

        private static string ReadLine(Stream s)
        {
            var sb = new StringBuilder();
            int b;
            while ((b = s.ReadByte()) >= 0)
            {
                if (b == '\n') break;
                if (b != '\r') sb.Append((char)b);
            }
            return sb.ToString();
        }

        private void Handle(Stream stream)
        {
            string requestLine = ReadLine(stream);
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string line;
            while ((line = ReadLine(stream)).Length > 0)
            {
                int colon = line.IndexOf(':');
                if (colon > 0) headers[line.Substring(0, colon).Trim()] = line.Substring(colon + 1).Trim();
            }
            var body = new byte[headers.TryGetValue("Content-Length", out var len) ? int.Parse(len) : 0];
            int read = 0;
            while (read < body.Length)
            {
                int n = stream.Read(body, read, body.Length - read);
                if (n <= 0) break;
                read += n;
            }
            var parts = requestLine.Split(' ');
            string method = parts[0], target = parts.Length > 1 ? parts[1] : "/";
            string path = target.Split('?')[0];
            lock (gate)
            {
                if (method == "POST" && path == "/token")
                {
                    var form = FilmYouTube.ParseQuery(Encoding.UTF8.GetString(body));
                    TokenRequests.Add(form);
                    if (form.TryGetValue("grant_type", out var grant) && grant == "authorization_code")
                        Send(stream, 200, "{\"access_token\":\"access-1\",\"expires_in\":3600,\"refresh_token\":\"refresh-abc\",\"token_type\":\"Bearer\"}");
                    else
                        Send(stream, 200, "{\"access_token\":\"access-2\",\"expires_in\":3600,\"token_type\":\"Bearer\"}");
                }
                else if (method == "POST" && path == "/revoke")
                {
                    Revoked.Add(FilmYouTube.ParseQuery(Encoding.UTF8.GetString(body)).TryGetValue("token", out var t) ? t : "");
                    Send(stream, 200, "{}");
                }
                else if (method == "POST" && path == "/upload/youtube/v3/videos")
                {
                    StartAttempts++;
                    UploadAuth.Add(headers.TryGetValue("Authorization", out var auth) ? auth : "");
                    if (RejectFirstStart && StartAttempts == 1)
                    {
                        Send(stream, 401, "{\"error\":{\"message\":\"Invalid Credentials\"}}");
                        return;
                    }
                    Metadata = Encoding.UTF8.GetString(body);
                    DeclaredLength = headers.TryGetValue("X-Upload-Content-Length", out var l) ? l : "";
                    DeclaredType = headers.TryGetValue("X-Upload-Content-Type", out var ty) ? ty : "";
                    Send(stream, 200, "", "Location: " + Url("/session/abc"));
                }
                else if (method == "PUT" && path == "/session/abc")
                {
                    string range = headers.TryGetValue("Content-Range", out var r) ? r : "";
                    long total = long.Parse(range.Substring(range.LastIndexOf('/') + 1));
                    if (range.StartsWith("bytes */"))
                    {
                        StatusQueries++;
                        SendProgress(stream, total);
                        return;
                    }
                    Chunks++;
                    if (Chunks == 2 && Failures == 0)
                    {
                        Failures++;
                        Send(stream, 503, "{\"error\":{\"message\":\"Backend Error\"}}");
                        return;
                    }
                    long from = long.Parse(range.Substring(6, range.IndexOf('-') - 6));
                    if (from == Received.Length) Received.Write(body, 0, body.Length);
                    SendProgress(stream, total);
                }
                else Send(stream, 404, "{}");
            }
        }

        private void SendProgress(Stream stream, long total)
        {
            if (Received.Length >= total) Send(stream, 201, "{\"id\":\"vid123\",\"kind\":\"youtube#video\"}");
            else Send(stream, 308, "", Received.Length > 0 ? "Range: bytes=0-" + (Received.Length - 1) : null);
        }

        private static void Send(Stream stream, int code, string body, string extraHeader = null)
        {
            var payload = Encoding.UTF8.GetBytes(body);
            string reason = code == 200 ? "OK" : code == 201 ? "Created" : code == 308 ? "Resume Incomplete" : code == 401 ? "Unauthorized" : code == 503 ? "Service Unavailable" : "Not Found";
            var head = "HTTP/1.1 " + code + " " + reason + "\r\nContent-Type: application/json\r\nContent-Length: " + payload.Length +
                "\r\nConnection: close\r\n" + (extraHeader != null ? extraHeader + "\r\n" : "") + "\r\n";
            var bytes = Encoding.ASCII.GetBytes(head);
            stream.Write(bytes, 0, bytes.Length);
            stream.Write(payload, 0, payload.Length);
            stream.Flush();
        }

        public void Dispose()
        {
            stopping = true;
            try { listener.Stop(); } catch (Exception) { }
        }
    }

    private static string BrowserAnswer(string url, Action<string> fail)
    {
        var query = FilmYouTube.ParseQuery(url.Substring(url.IndexOf('?') + 1));
        if (query["response_type"] != "code" || query["code_challenge_method"] != "S256" || string.IsNullOrEmpty(query["code_challenge"]) ||
            query["scope"] != FilmYouTube.Scope || !query["redirect_uri"].StartsWith("http://127.0.0.1:"))
            fail("Bad consent URL: " + url);
        var redirect = new Uri(query["redirect_uri"]);
        string Get(string target)
        {
            using (var client = new System.Net.Sockets.TcpClient("127.0.0.1", redirect.Port))
            using (var stream = client.GetStream())
            {
                var request = Encoding.ASCII.GetBytes("GET " + target + " HTTP/1.1\r\nHost: 127.0.0.1\r\n\r\n");
                stream.Write(request, 0, request.Length);
                using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
            }
        }
        string favicon = Get("/favicon.ico");
        if (!favicon.StartsWith("HTTP/1.1 404")) fail("A stray browser request should get a 404: " + favicon);
        string wrong = Get("/?code=evil&state=wrong");
        if (!wrong.StartsWith("HTTP/1.1 400")) fail("An answer with the wrong state must be refused: " + wrong);
        return Get("/?code=CODE123&scope=" + Uri.EscapeDataString(FilmYouTube.Scope) + "&state=" + Uri.EscapeDataString(query["state"]));
    }

    IEnumerator YouTubeUpload(FilmmakerController controller)
    {
        currentCase = "youtube sign in and resumable upload";
        string folder = Path.Combine(work, "youtube");
        var google = new FakeGoogle();
        var keep = (FilmYouTube.AuthEndpoint, FilmYouTube.TokenEndpoint, FilmYouTube.RevokeEndpoint, FilmYouTube.UploadEndpoint,
            FilmYouTube.OpenBrowser, FilmYouTube.ChunkSize, FilmYouTube.RetryDelaySeconds);
        string browserFailure = null, browserPage = null;
        try
        {
            FilmYouTube.AuthEndpoint = google.Url("/auth");
            FilmYouTube.TokenEndpoint = google.Url("/token");
            FilmYouTube.RevokeEndpoint = google.Url("/revoke");
            FilmYouTube.UploadEndpoint = google.Url("/upload/youtube/v3/videos");
            FilmYouTube.ChunkSize = 256 * 1024;
            FilmYouTube.RetryDelaySeconds = 0.05f;
            FilmYouTube.OpenBrowser = url => System.Threading.Tasks.Task.Run(() =>
            {
                try { browserPage = BrowserAnswer(url, m => browserFailure ??= m); }
                catch (Exception e) { browserFailure ??= e.Message; }
            });

            var yt = new FilmYouTube(folder) { ClientId = "test-client.apps.googleusercontent.com", ClientSecret = "test-secret" };
            Require(!yt.SignedIn, "Starts signed out");
            Require(yt.SignIn(), "Sign in starts");
            yield return WaitFor(() => !yt.Working, 15f, "sign in");
            Require(browserFailure == null, browserFailure);
            Require(yt.SignedIn && yt.State == FilmUploadState.Idle, "Signed in: " + yt.Status);
            yield return WaitFor(() => browserPage != null, 5f, "the browser page");
            Require(browserPage.Contains("Signed in"), "The browser tab is told it can close");
            var exchange = google.TokenRequests.Find(t => t["grant_type"] == "authorization_code");
            Require(exchange != null && exchange["code"] == "CODE123" && exchange["client_id"] == yt.ClientId && exchange["client_secret"] == "test-secret",
                "The code is exchanged with the client's id and secret");
            var consent = FilmYouTube.ParseQuery(yt.LastSignInUrl.Substring(yt.LastSignInUrl.IndexOf('?') + 1));
            string challenge = Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(Encoding.ASCII.GetBytes(exchange["code_verifier"])))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            Require(challenge == consent["code_challenge"], "PKCE: the verifier matches the challenge");
            Require(exchange["redirect_uri"] == consent["redirect_uri"], "The same redirect address is used for the exchange");

            Require(File.Exists(yt.AccountPath), "The login is saved");
            Require(!Encoding.UTF8.GetString(File.ReadAllBytes(yt.AccountPath)).Contains("refresh-abc"), "and encrypted, not in plain text");
            var reloaded = new FilmYouTube(folder);
            Require(reloaded.SignedIn && reloaded.ClientId == yt.ClientId, "A new session reads the saved login back");

            string movie = Path.Combine(folder, "movie.mp4");
            var bytes = new byte[700 * 1024 + 123];
            new System.Random(5).NextBytes(bytes);
            File.WriteAllBytes(movie, bytes);
            var meta = new FilmYouTubeSettings { title = "Film Test <Upload>", description = "desc", tags = "gorilla, tag, gorilla", privacy = "unlisted" };
            Require(reloaded.Upload(movie, meta, "fallback"), "Upload starts: " + reloaded.Status);
            yield return WaitFor(() => !reloaded.Working, 30f, "the upload");
            Require(google.Error == null, "Fake Google: " + google.Error);
            Require(reloaded.State == FilmUploadState.Done && reloaded.VideoId == "vid123", "Upload finished: " + reloaded.Status);
            Require(reloaded.VideoUrl == "https://youtu.be/vid123", "Video link");
            Require(google.Received.ToArray().SequenceEqual(bytes), $"YouTube got every byte in order ({google.Received.Length} of {bytes.Length})");
            Require(google.Chunks >= 3 && google.Failures == 1 && google.StatusQueries >= 1 && reloaded.Retries >= 1,
                $"A dropped chunk was resumed (chunks {google.Chunks}, queries {google.StatusQueries}, retries {reloaded.Retries})");
            Require(google.TokenRequests.Exists(t => t["grant_type"] == "refresh_token" && t["refresh_token"] == "refresh-abc"), "An expired access token is refreshed");
            Require(google.UploadAuth.Last() == "Bearer access-2", "and the upload retried with the new one");
            Require(google.DeclaredLength == bytes.Length.ToString() && google.DeclaredType == "video/mp4", "Size and type are declared up front");
            var json = Newtonsoft.Json.Linq.JObject.Parse(google.Metadata);
            Require((string)json["snippet"]["title"] == "Film Test ‹Upload›" && (string)json["status"]["privacyStatus"] == "unlisted" &&
                    (bool)json["status"]["selfDeclaredMadeForKids"] == false && json["snippet"]["tags"].Count() == 2,
                "Title (cleaned), visibility, made-for-kids and tags are sent: " + google.Metadata);

            Require(!reloaded.Upload(Path.Combine(folder, "missing.mp4"), meta, "x") && reloaded.State == FilmUploadState.Failed, "A missing file is refused");
            Require(!FilmYouTube.IsUploadable("a.png") && FilmYouTube.IsUploadable("b.MP4"), "Only video files upload");

            reloaded.SignOut();
            Require(!reloaded.SignedIn, "Signed out");
            yield return WaitFor(() => google.Revoked.Count > 0, 5f, "the revoke");
            Require(google.Revoked[0] == "refresh-abc", "Signing out revokes the permission");
            Require(!new FilmYouTube(folder).SignedIn, "and forgets the saved login");

            var keepDefault = (FilmYouTube.DefaultClientId, FilmYouTube.DefaultClientSecret);
            try
            {
                FilmYouTube.DefaultClientId = "";
                FilmYouTube.DefaultClientSecret = "";
                var none = new FilmYouTube(Path.Combine(work, "youtube-none"));
                Require(!none.HasClient && !none.SignIn() && none.State == FilmUploadState.Failed && none.Status.Contains("not set up"),
                    "Without any client, sign-in says it is not set up: " + none.Status);
                string builtIn = Path.Combine(work, "youtube-builtin");
                Directory.CreateDirectory(builtIn);
                File.WriteAllText(Path.Combine(builtIn, "youtube-client.json"),
                    "{\"clientId\": \"gphys-client.apps.googleusercontent.com\", \"clientSecret\": \"gphys-secret\"}");
                var plain = new FilmYouTube(builtIn);
                Require(plain.HasClient && !plain.UsingOwnClient && plain.ActiveClientId == "gphys-client.apps.googleusercontent.com",
                    "GPhys's client is used when you have none of your own");
                int tokenRequests = google.TokenRequests.Count;
                browserPage = null;
                Require(plain.SignIn(), "One-click sign in starts");
                yield return WaitFor(() => !plain.Working, 15f, "one-click sign in");
                Require(browserFailure == null, browserFailure);
                Require(plain.SignedIn, "Signed in with GPhys's client: " + plain.Status);
                var builtInExchange = google.TokenRequests.Skip(tokenRequests).FirstOrDefault(t => t["grant_type"] == "authorization_code");
                Require(builtInExchange != null && builtInExchange["client_id"] == "gphys-client.apps.googleusercontent.com" && builtInExchange["client_secret"] == "gphys-secret",
                    "The code is exchanged with GPhys's client");
                var again = new FilmYouTube(builtIn);
                Require(again.SignedIn, "and the login is kept");
                again.SignOut();
            }
            finally
            {
                (FilmYouTube.DefaultClientId, FilmYouTube.DefaultClientSecret) = keepDefault;
            }

            controller.UI.OpenYouTube(movie);
            Require(controller.UI.YouTubeOpen && controller.UI.UploadPath == movie, "The YouTube window opens with the movie");
            for (int i = 0; i < 4; i++) yield return null;
            controller.UI.CloseDialog();
            Require(!controller.UI.YouTubeOpen, "and closes");
        }
        finally
        {
            (FilmYouTube.AuthEndpoint, FilmYouTube.TokenEndpoint, FilmYouTube.RevokeEndpoint, FilmYouTube.UploadEndpoint,
                FilmYouTube.OpenBrowser, FilmYouTube.ChunkSize, FilmYouTube.RetryDelaySeconds) = keep;
            google.Dispose();
        }
        Pass();
        currentCase = "editor ui";
    }


    IEnumerator BakedArrays()
    {
        currentCase = "saved models keep texture arrays, every uv component and property blocks";
        Require(arrayMaterial != null && arrayMaterial.HasProperty("_BaseMap_Atlas"), "The texture-array test material is in the build");
        var colours = new[] { Color.red, Color.green, Color.blue, Color.yellow };
        var array = new Texture2DArray(8, 8, 4, TextureFormat.RGBA32, false) { name = "FilmTestAtlas" };
        for (int s = 0; s < 4; s++) array.SetPixels(Enumerable.Repeat(colours[s], 64).ToArray(), s);
        array.Apply();

        var mesh = new Mesh { name = "AtlasQuad" };
        mesh.vertices = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        mesh.SetUVs(1, new List<Vector3> { new Vector3(0, 0, 2), new Vector3(1, 0, 2), new Vector3(0, 1, 2), new Vector3(1, 1, 2) });
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        mesh.RecalculateBounds();
        var go = new GameObject("AtlasThing");
        go.transform.position = new Vector3(0f, -600f, 0f);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        var material = new Material(arrayMaterial) { name = "AtlasFace (Instance)" };
        material.SetTexture("_BaseMap_Atlas", array);
        material.SetFloat("_BaseMap_AtlasSlice", 1f);
        renderer.sharedMaterial = material;
        var block = new MaterialPropertyBlock();
        block.SetColor("_Tint", Color.magenta);
        renderer.SetPropertyBlock(block);

        var template = FilmTemplates.CreateTemplate(go, "Atlas");
        Require(FilmTemplates.HasBlocks(template), "The original's property block is kept with the template");
        var puppet = FilmPuppet.Create(template, null, null, "atlas");
        var puppetRenderer = puppet.root.GetComponentInChildren<MeshRenderer>();
        Require(puppetRenderer.HasPropertyBlock(), "Puppets get the property block Instantiate leaves behind");
        var read = new MaterialPropertyBlock();
        puppetRenderer.GetPropertyBlock(read);
        Require((Vector4)read.GetColor("_Tint") == (Vector4)Color.magenta, "with the same values");
        puppet.Destroy();

        string path = Path.Combine(work, "atlas.gfasset");
        FilmAssets.Save(path, new List<(string, GameObject)> { ("atlas", template) });
        var loaded = FilmAssets.Load(path)["atlas"];
        var loadedRenderer = loaded.GetComponentInChildren<MeshRenderer>();
        var loadedArray = loadedRenderer.sharedMaterial.GetTexture("_BaseMap_Atlas") as Texture2DArray;
        Require(loadedArray != null && loadedArray.depth == 4, "A texture array comes back as a texture array: " + loadedRenderer.sharedMaterial.GetTexture("_BaseMap_Atlas"));
        Near(loadedRenderer.sharedMaterial.GetFloat("_BaseMap_AtlasSlice"), 1f, 1e-4f, "The slice property is kept");
        Color Slice(int s)
        {
            var picture = new Texture2D(2, 2);
            picture.LoadImage(FilmAssets.EncodeSlice(loadedArray, s, 64));
            var c = picture.GetPixel(4, 4);
            Object.Destroy(picture);
            return c;
        }
        var s1 = Slice(1);
        var s2 = Slice(2);
        Require(s1.g > 0.8f && s1.r < 0.2f && s1.b < 0.2f, "The slice the material names is saved (green): " + s1);
        Require(s2.b > 0.8f && s2.r < 0.2f && s2.g < 0.2f, "The slice the mesh's UV1.z names is saved (blue): " + s2);
        Require(Slice(0).a < 0.1f && Slice(3).a < 0.1f, "Slices nothing uses are left out");
        var loadedMesh = loaded.GetComponentInChildren<MeshFilter>().sharedMesh;
        var uv1 = new List<Vector3>();
        loadedMesh.GetUVs(1, uv1);
        Require(uv1.Count == 4 && uv1.All(v => Mathf.Abs(v.z - 2f) < 1e-4f), "UV1 keeps its third component");
        Require(loadedMesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord1) == 3, "UV1 has three components");

        FilmTemplates.DestroyTemplate(template);
        Object.Destroy(loaded);
        Object.Destroy(go);
        Object.Destroy(array);
        yield return null;
        Pass();
    }


    IEnumerator GibTake(FilmmakerController controller)
    {
        currentCase = "gib a player in its own take";
        var testHost = (FilmTestHost)host;
        var ui = controller.UI;
        var p = controller.Project;
        float oldLead = FilmmakerController.GibLeadIn, oldLength = FilmmakerController.GibTakeSeconds;
        FilmmakerController.GibLeadIn = 0.3f;
        FilmmakerController.GibTakeSeconds = 1.2f;
        p.record.countdownSeconds = 0;
        var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "TestPlayer";
        player.transform.position = new Vector3(2f, 1f, 4f);
        var skinObject = new GameObject("Skin");
        skinObject.transform.SetParent(player.transform, false);
        var skin = skinObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = player.GetComponent<MeshFilter>().sharedMesh;
        skin.sharedMaterial = player.GetComponent<Renderer>().sharedMaterial;
        testHost.GibPlayerObject = player;
        testHost.GibSkin = skin;
        try
        {
            testHost.GibReason = "Gore is off in this test.";
            Require(controller.GibPlayer(player, FilmGib.Explode, "Tester") == "Gore is off in this test.", "A host that can't gib says why");
            Require(controller.Mode == FilmMode.Editor, "and no take starts");
            testHost.GibReason = null;

            ui.OpenGib("Tester");
            Require(ui.GibOpen && ui.GibPlayers.Count == 1 && ui.GibPlayers[0].label == "Tester", "The gib window lists the live players");
            for (int i = 0; i < 3; i++) yield return null;
            Require(!ui.ChooseGib(5, FilmGib.Head), "An unknown player is refused");
            int recordings = p.recordings.Count;
            controller.Host.SetWorldFrozen(true);
            Require(ui.ChooseGib(0, FilmGib.Explode), "Blow the player up");
            Require(!ui.GibOpen && controller.Mode == FilmMode.Recording && controller.GibTakeRunning, "A take starts on its own");
            Require(controller.GibTakeInEditor && Time.timeScale > 0f && controller.LiveHiddenCount == 0,
                $"The editor stays up, with the live world shown and moving (time scale {Time.timeScale}, {controller.LiveHiddenCount} hidden)");
            int repaints = ui.RepaintCount;
            for (int i = 0; i < 3; i++) yield return null;
            Require(ui.RepaintCount > repaints, "The editor is still drawn during the gib take");
            yield return WaitFor(() => controller.Mode == FilmMode.Editor, 6f, "the gib take to stop by itself");
            Require(testHost.Gibs == 1 && testHost.GibEnds == 1, $"The player was gibbed once and put back after the take ({testHost.Gibs}, {testHost.GibEnds})");
            Require(testHost.Pieces.Count == 0 && player.GetComponent<Renderer>().forceRenderingOff == false, "The pieces are cleared and the player shows again");
            Require(p.recordings.Count == recordings + 1 && p.recordings[recordings].name.StartsWith("Gib Tester"), "The take is named after the gib: " + p.recordings[recordings].name);
            var rec = controller.Library.Get(p.recordings[recordings].id).recording;
            var body = rec.tracks.Find(t => t.label == "Tester");
            Require(body != null, "The player is in the take");
            var events = body.renderers[0].enabled;
            Require(body.renderers[0].restEnabled && events != null && events.Exists(e => !e.value), "The body hidden by gore (forceRenderingOff) is recorded as hidden");
            var bodies = rec.tracks.Where(t => t.label == "Tester").ToList();
            Require(bodies.Count == 2 && bodies[0].endFrame == bodies[1].startFrame && bodies[0].endReason == FilmTrackEnd.Disabled,
                $"A swapped mesh restarts the track ({bodies.Count} tracks" + (bodies.Count == 2 ? $", {bodies[0].endFrame} → {bodies[1].startFrame}, {bodies[0].endReason})" : ")"));
            var library = controller.Library.Get(p.recordings[recordings].id);
            GameObject before = null, after = null;
            if (bodies.Count == 2)
            {
                library.templates.TryGetValue(bodies[0].id, out before);
                library.templates.TryGetValue(bodies[1].id, out after);
            }
            var beforeSkin = before != null ? before.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            var afterSkin = after != null ? after.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            Require(beforeSkin != null && afterSkin != null && !beforeSkin.sharedMesh.name.StartsWith("cut") && afterSkin.sharedMesh.name.StartsWith("cut"),
                $"The restarted track's copy has the new mesh ({beforeSkin?.sharedMesh?.name} → {afterSkin?.sharedMesh?.name})");
            var gibs = rec.tracks.Where(t => t.label.StartsWith("TestGib")).ToList();
            Require(gibs.Count == 3, $"Every piece is a track of its own ({gibs.Count})");
            float leadIn = rec.frameTimes[gibs[0].startFrame];
            Require(leadIn > 0.2f, "The pieces appear after the lead-in, at " + leadIn);

            testHost.FailGib = true;
            Require(controller.GibPlayer(player, FilmGib.Head, "Tester") == null, "A take starts even if the gore will fail");
            yield return WaitFor(() => controller.Mode == FilmMode.Editor, 4f, "a failed gib to cancel its take");
            Require(p.recordings.Count == recordings + 1 && controller.LastMessage.StartsWith("Could not gib"), "A failed gib keeps no take and says so: " + controller.LastMessage);
            testHost.FailGib = false;
            controller.DeleteRecording(p.recordings[recordings].id);
            Require(p.recordings.Count == recordings, "The gib take can be deleted");

            FilmmakerController.GibTakeSeconds = 60f;
            window = FindOwnWindow();
            Require(window != IntPtr.Zero, "Player window not found");
            Require(controller.GibPlayer(player, FilmGib.LeftArm, "Tester") == null, "A second gib take starts");
            yield return WaitFor(() => testHost.Gibs == 2, 3f, "the second gib");
            yield return Key(0x78);
            yield return WaitFor(() => controller.Mode == FilmMode.Editor, 3f, "F9 to stop the gib take");
            Require(p.recordings.Count == recordings + 1 && testHost.GibEnds == 2, $"F9 keeps the take and puts the player back ({p.recordings.Count - recordings}, {testHost.GibEnds})");
            controller.DeleteRecording(p.recordings[recordings].id);
            Require(controller.GibPlayer(player, FilmGib.RightArm, "Tester") == null, "A third gib take starts");
            yield return WaitFor(() => testHost.Gibs == 3, 3f, "the third gib");
            for (int i = 0; i < 3; i++) yield return null;
            yield return Click(ui.RecordingStopRect.center);
            yield return WaitFor(() => controller.Mode == FilmMode.Editor, 3f, "the Stop take button to stop the gib take");
            Require(p.recordings.Count == recordings + 1 && testHost.GibEnds == 3, "Stop take keeps the take");
            controller.DeleteRecording(p.recordings[recordings].id);
            Require(controller.LiveHiddenCount > 0 || !p.environment.hideLiveEntities, "The live world is hidden again after the take");
        }
        finally
        {
            FilmmakerController.GibLeadIn = oldLead;
            FilmmakerController.GibTakeSeconds = oldLength;
            testHost.GibPlayerObject = null;
            testHost.GibSkin = null;
            Object.Destroy(player);
        }
        Pass();
        currentCase = "editor ui";
    }


    IEnumerator SpecialSets(FilmmakerController controller)
    {
        currentCase = "special models animate and switch things on and off";
        var testHost = (FilmTestHost)host;
        var ui = controller.UI;
        var p = controller.Project;

        var sw = new FilmSwitch { name = "Test" };
        sw.Set(1f, true);
        sw.Set(1f, true);
        sw.Set(2f, false);
        sw.Set(3f, false);
        Require(sw.keys.Count == 2, "Keys that change nothing are dropped: " + sw.keys.Count);
        Require(!sw.StateAt(0.5f) && sw.StateAt(1.5f, out float since, out float on) && Mathf.Abs(since - 0.5f) < 1e-4f && Mathf.Abs(on - 0.5f) < 1e-4f, "On between its keys");
        Require(!sw.StateAt(2.5f, out _, out on) && Mathf.Abs(on - 1f) < 1e-4f, "Off after, having run for a second");
        sw.startOn = true;
        Require(sw.StateAt(0.5f, out since, out _) && since >= 999f, "On from the start counts as long ago");
        Require(sw.Changes().Count == 2 && sw.Changes()[0] == (0f, true), "A start that is on counts as switching on at 0");

        var source = new GameObject("LampRobot");
        source.transform.position = new Vector3(0f, -700f, 0f);
        var bodyPart = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bodyPart.name = "Body";
        bodyPart.transform.SetParent(source.transform, false);
        var hidden = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        hidden.name = "HiddenPart";
        hidden.transform.SetParent(source.transform, false);
        hidden.SetActive(false);
        var skinObject = new GameObject("Skin");
        skinObject.transform.SetParent(source.transform, false);
        var skin = skinObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = bodyPart.GetComponent<MeshFilter>().sharedMesh;
        skin.sharedMaterial = white;
        testHost.LampSource = source;
        var spawned = new List<GameObject>();
        FilmTemplates.PuppetCreated = root =>
        {
            spawned.Add(root);
            foreach (var s in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.gameObject.AddComponent<FilmTestFixer>();
        };
        try
        {
            var specials = new List<FilmSpecialSet>();
            host.ListSpecialSets(specials);
            Require(specials.Count == 1 && specials[0].key == "test:lamp", "The host lists its own models");
            int prepared = testHost.Prepared;
            var set = controller.AddSpecialSet("test:lamp", "Lamp Robot");
            Require(set != null && set.sourceKey == "test:lamp" && set.name == "Lamp Robot", "A set of the host's model is created");
            Require(controller.AddSpecialSet("test:nope", "Nope") == null, "An unknown model is refused");
            var puppet = controller.Playback.FindPuppet(set.id, -1);
            Require(puppet != null && testHost.Prepared == prepared + 1, "The host dresses the puppet once when it spawns");
            Require(spawned.Contains(puppet.root) && puppet.root.transform.Find("Skin").GetComponent<FilmTestFixer>() != null,
                "Every skinned renderer the Filmmaker spawns gets the fixer");
            Require(puppet.root.transform.Find("HiddenPart").gameObject.activeSelf, "Parts the source hides are shown on the model before it spawns");
            var lamp = puppet.root.transform.Find("Lamp");
            Require(lamp != null && lamp.GetComponent<Light>() != null, "The host's additions are on the puppet");

            Require(host.PuppetSwitches(set).SequenceEqual(new[] { "Lamp" }), "The model has a Lamp switch");
            controller.Seek(1f);
            set.Switch("Lamp").Set(1f, true);
            set.Switch("Lamp").Set(2f, false);
            controller.Seek(0.5f);
            controller.Evaluate();
            Require(!lamp.GetComponent<Light>().enabled && Mathf.Abs(testHost.LastPoseT - 0.5f) < 1e-4f, "Off before it is switched on");
            controller.Seek(1.5f);
            controller.Evaluate();
            Require(lamp.GetComponent<Light>().enabled && Mathf.Abs(testHost.LastSince - 0.5f) < 1e-3f, "On after, posed by the host with the time since");
            controller.Seek(2.5f);
            controller.Evaluate();
            Require(!lamp.GetComponent<Light>().enabled && Mathf.Abs(testHost.LastOn - 1f) < 1e-3f, "Off again, having been on for a second");

            ui.Select(FilmSelection.Of(FilmSelectionKind.Puppet, set.id));
            for (int i = 0; i < 4; i++) yield return null;

            var back = FilmJson.FromJson<FilmProject>(FilmJson.ToJson(p));
            back.Repair();
            var backSet = back.FindPuppet(set.id);
            Require(backSet != null && backSet.FindSwitch("Lamp") != null && backSet.FindSwitch("Lamp").keys.Count == 2, "Switches are saved with the project");

            testHost.SwitchClip = tone;
            testHost.LoopClip = tone;
            int done = -1;
            Require(controller.AddSwitchSounds(set, "Lamp", n => done = n), "Switch sounds start importing");
            yield return WaitFor(() => done >= 0, 10f, "the switch sounds to import");
            int loops = Mathf.CeilToInt(1f / tone.length - 0.01f);
            string tag = set.id + "/Lamp";
            var placed = p.sounds.Where(s => s.generatedBy == tag).ToList();
            Require(done == 2 + loops && placed.Count == done, $"On, off and {loops} running sounds are placed ({done}, {placed.Count})");
            Require(placed.Exists(s => s.name.EndsWith("(on)") && Mathf.Abs(s.start - 1f) < 1e-4f) && placed.Exists(s => s.name.EndsWith("(off)") && Mathf.Abs(s.start - 2f) < 1e-4f),
                "They sit at the switches");
            var lastLoop = placed.Where(s => s.name.EndsWith("(loop)")).OrderBy(s => s.start).Last();
            float loopEnd = lastLoop.start + (lastLoop.trimOut > 0f ? lastLoop.trimOut : tone.length);
            Near(loopEnd, 2f, 0.01f, "The running sound stops when it is switched off");
            int files = Directory.GetFiles(Path.Combine(controller.ProjectFolder, "sounds")).Length;
            done = -1;
            Require(controller.AddSwitchSounds(set, "Lamp", n => done = n), "Redo the sounds");
            yield return WaitFor(() => done >= 0, 10f, "the switch sounds to be redone");
            Require(p.sounds.Count(s => s.generatedBy == tag) == placed.Count, "Redoing replaces them");
            Require(Directory.GetFiles(Path.Combine(controller.ProjectFolder, "sounds")).Length == files, "and reuses the imported files");
            Require(!controller.AddSwitchSounds(set, "Nothing"), "A switch never turned on has no sounds");
            ui.Select(default);
        }
        finally
        {
            FilmTemplates.PuppetCreated = null;
            testHost.LampSource = null;
            Object.Destroy(source);
        }
        Pass();
        currentCase = "editor ui";
    }



    IEnumerator VoiceRecording(FilmmakerController controller)
    {
        currentCase = "voices: yours from the microphone, other players' from their speakers";
        var testHost = (FilmTestHost)host;
        var p = controller.Project;
        p.record.countdownSeconds = 0;
        var tone = MakeTone("FilmVoiceTone", 1f, 260f);

        var probe = new GameObject("FilmVoiceProbe").AddComponent<AudioSource>();
        probe.clip = tone;
        probe.loop = true;
        probe.Play();
        var probeTap = probe.gameObject.AddComponent<FilmVoiceTap>();
        probeTap.On = true;
        var probeWatch = Stopwatch.StartNew();
        while (probeWatch.Elapsed.TotalSeconds < 0.6 && probeTap.Blocks.IsEmpty) yield return null;
        bool audioThread = !probeTap.Blocks.IsEmpty;
        Object.Destroy(probe.gameObject);
        if (!audioThread) Debug.LogWarning("[FilmTest] No audio output here: other players' voices are not checked.");

        var myHead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        myHead.name = "MyHead";
        myHead.AddComponent<Rigidbody>().isKinematic = true;
        var theirHead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        theirHead.name = "TheirHead";
        theirHead.transform.position = new Vector3(3f, 1.5f, 2f);
        theirHead.AddComponent<Rigidbody>().isKinematic = true;
        var speaker = new GameObject("TheirSpeaker").AddComponent<AudioSource>();
        speaker.transform.SetParent(theirHead.transform, false);
        speaker.clip = tone;
        speaker.loop = true;
        speaker.spatialBlend = 1f;
        speaker.minDistance = 3f;
        speaker.maxDistance = 30f;
        speaker.rolloffMode = AudioRolloffMode.Linear;
        speaker.Play();
        var mic = new FilmTestMicrophone();
        testHost.Microphone = mic;
        testHost.MyHead = myHead.transform;
        testHost.Speaker = speaker;
        testHost.TheirHead = theirHead.transform;
        string id = null;
        try
        {
            int recordings = p.recordings.Count;
            controller.StartRecording();
            Require(controller.Mode == FilmMode.Recording, "Recording");
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalSeconds < 3.6) yield return null;
            controller.StopRecording();
            Require(mic.Started && mic.Stopped, "The microphone is opened for the take and closed after it");
            Require(p.recordings.Count == recordings + 1, "The take is kept");
            id = p.recordings[recordings].id;
            var rec = controller.Library.Get(id).recording;

            var mine = rec.audioEvents.Where(e => FilmVoiceCapture.IsLocalVoiceKey(e.clip)).ToList();
            Require(mine.Count == 2, "Each time you spoke is a sound of its own, the silence between left out: " + mine.Count);
            Require(mine[0].time >= 0f && mine[0].time < 0.45f && mine[1].time > 2.1f && mine[1].time < 2.8f,
                $"Your voice is where you spoke: {mine[0].time:0.00}s and {mine[1].time:0.00}s");
            foreach (var e in mine)
            {
                var info = rec.FindClip(e.clip);
                Require(info != null && info.data != null && info.channels == 1, "Your voice is kept in the take");
                Require(info.Length > 0.5f && info.Length < 1.4f, "and only around what you said: " + info.Length + "s");
                float peak = info.data.Max(x => Mathf.Abs(x));
                Require(peak > 0.25f, "and is what the microphone heard: peak " + peak);
                var track = rec.tracks.Find(t => t.id == e.track);
                Require(track != null && track.label == "MyHead", "Your voice follows your head: " + (track?.label ?? "unbound"));
            }
            Require(!rec.audioEvents.Exists(e => e.clip.StartsWith("FilmVoiceTone")), "A voice speaker is never recorded as an ordinary sound (its clip is a stream)");

            var voiceClip = p.clips.Find(c => c.recordingId == id);
            controller.AudioPreview.StartAt(voiceClip.start + mine[1].time + 0.15f);
            Require(controller.AudioPreview.IsPlaying(mine[1].clip), $"Your voice plays in the preview ({controller.AudioPreview.ActiveCount} sounds playing)");
            controller.AudioPreview.StopAll();

            if (audioThread)
            {
                var theirs = rec.audioEvents.Where(e => e.clip.StartsWith(FilmVoiceCapture.RemotePrefix)).ToList();
                Require(theirs.Count >= 1, "The other player's voice is recorded");
                float total = theirs.Sum(e => rec.FindClip(e.clip).Length);
                Require(total > 2f, "for as long as they talked: " + total + "s");
                Require(theirs.All(e => rec.tracks.Find(t => t.id == e.track)?.label == "TheirHead"), "following their head");
                Require(Mathf.Approximately(theirs[0].spatialBlend, 1f) && theirs[0].rolloff == AudioRolloffMode.Linear &&
                        Mathf.Approximately(theirs[0].minDistance, FilmVoiceCapture.MinVoiceDistance) && Mathf.Approximately(theirs[0].maxDistance, FilmVoiceCapture.MaxVoiceDistance),
                    $"heard in 3D the way their speaker is, over a longer range ({theirs[0].minDistance}-{theirs[0].maxDistance} m)");
            }

            Require(controller.SaveProjectAs("Voice Test"), "Save with voices");
            var reloaded = FilmRecording.Load(FilmLibrary.RecordingPath(controller.ProjectFolder, id));
            reloaded.LoadAudio(FilmLibrary.AudioPath(controller.ProjectFolder, id));
            Require(reloaded != null && reloaded.audioEvents.Count(e => FilmVoiceCapture.IsLocalVoiceKey(e.clip)) == 2 &&
                    reloaded.audioClips.Where(c => FilmVoiceCapture.IsLocalVoiceKey(c.key)).All(c => c.data != null && c.data.Length > 0),
                "Voices survive saving");

            var clip = p.clips.Find(c => c.recordingId == id);
            var keepMode = p.render.audio;
            p.render.audio = FilmAudioMode.LiveMix;
            string mixPath = Path.Combine(work, "voices_mix.wav");
            var result = FilmAudioMixer.Render(p, controller.Library, controller.ProjectFolder ?? work, clip.start, clip.start + 3.5f, 48000,
                (float t, out Vector3 lp, out Quaternion lr) => { lp = myHead.transform.position; lr = Quaternion.identity; }, mixPath);
            p.render.audio = keepMode;
            Require(result.usedMode == FilmAudioMode.LiveMix && result.eventsMixed == 2, "A live-mix export adds your voice: " + result.eventsMixed);
            var mixed = FilmWavData.Load(mixPath);
            Require(Rms(mixed, 0.3, 0.6) > 0.02f, "and it is audible");
        }
        finally
        {
            testHost.Microphone = null;
            testHost.Speaker = null;
            Object.Destroy(myHead);
            Object.Destroy(theirHead);
        }
        if (id != null) controller.DeleteRecording(id);
        for (int i = 0; i < 3; i++) yield return null;
        Pass();
        currentCase = "editor ui";
    }

    IEnumerator VrRecording(FilmmakerController controller)
    {
        currentCase = "vr: record from the headset, edit on the monitor";
        var testHost = (FilmTestHost)host;
        var p = controller.Project;
        int oldVrCountdown = FilmmakerController.VrCountdownSeconds;
        p.record.countdownSeconds = 0;
        testHost.VR = true;
        try
        {
            Require(controller.Mode == FilmMode.Editor, "The editor is open");
            int recordings = p.recordings.Count;
            testHost.Gesture = true;
            yield return null;
            Require(controller.Mode == FilmMode.Editor, "A quick press does nothing");
            yield return WaitFor(() => controller.Mode == FilmMode.Recording, 3f, "holding B and Y to start a take");
            var mover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mover.name = "VrMover";
            mover.AddComponent<Rigidbody>().isKinematic = true;
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalSeconds < 1.5)
            {
                mover.transform.position = new Vector3((float)watch.Elapsed.TotalSeconds, 0f, 3f);
                yield return null;
            }
            Require(controller.Mode == FilmMode.Recording, "Still holding the buttons does not stop the take it started");
            testHost.Gesture = false;
            for (int i = 0; i < 3; i++) yield return null;
            testHost.Gesture = true;
            yield return WaitFor(() => controller.Mode == FilmMode.Editor, 3f, "holding B and Y to stop the take");
            testHost.Gesture = false;
            Object.Destroy(mover);
            Require(p.recordings.Count == recordings + 1, "The take from the headset is in the editor");
            Require(controller.Library.Get(p.recordings[recordings].id).recording.tracks.Exists(t => t.label == "VrMover"), "and recorded the scene");
            Require(testHost.Notifications.Exists(n => n.Contains("take saved")), "The headset is told the take was saved");
            Require(testHost.ShowingOn > 0 && testHost.ShowingOff > 0, "The monitor is handed to the editor and back");

            FilmmakerController.VrCountdownSeconds = 3;
            controller.StartRecording();
            Require(controller.Mode == FilmMode.Countdown && controller.CountdownRemaining > 2f, "A take started from the PC counts down first");
            for (int i = 0; i < 3; i++) yield return null;
            testHost.Gesture = true;
            yield return WaitFor(() => controller.Mode == FilmMode.Editor, 3f, "the gesture to cancel the countdown");
            testHost.Gesture = false;
            Require(p.recordings.Count == recordings + 1, "A cancelled countdown keeps nothing");
            controller.DeleteRecording(p.recordings[recordings].id);
        }
        finally
        {
            testHost.VR = false;
            testHost.Gesture = false;
            FilmmakerController.VrCountdownSeconds = oldVrCountdown;
        }
        for (int i = 0; i < 3; i++) yield return null;
        Pass();
        currentCase = "editor ui";
    }


    private static Color FindColorNear(Texture2D screen, Vector2 gui, int radius, Func<Color, bool> match, out bool found)
    {
        found = false;
        for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                var c = screen.GetPixel(Mathf.RoundToInt(gui.x) + dx, screen.height - Mathf.RoundToInt(gui.y) + dy);
                if (match(c)) { found = true; return c; }
            }
        return screen.GetPixel(Mathf.RoundToInt(gui.x), screen.height - Mathf.RoundToInt(gui.y));
    }

    IEnumerator AnimationSets(FilmmakerController controller)
    {
        currentCase = "animation sets play the model's own animations";
        var ui = controller.UI;
        var p = controller.Project;
        Require(dancer != null, "The test prefab with an animator is in the build");
        var set = controller.AddPuppet("FilmDancer", "Dancer", null, FilmTrackKind.Npc);
        Require(set != null, "Animation set from a spawnable prefab");
        var clips = FilmMotionLibrary.Clips(set.sourceKey);
        Require(clips.Count == 2 && clips[0].name == "FilmLift" && clips[1].name == "FilmWave", "The model's animations are found: " + string.Join(", ", clips.Select(c => c.name)));
        var puppet = controller.Playback.FindPuppet(set.id, -1);
        Require(puppet != null && puppet.root.GetComponentInChildren<Animator>() == null, "The puppet is a stripped copy");
        var arm = puppet.root.transform.Find("Body/Arm");
        var body = puppet.root.transform.Find("Body");
        Require(arm != null && body != null, "Puppet keeps the model's hierarchy");

        var wave = ui.AddMotion(set.id, "FilmWave", 0f);
        Require(wave != null && set.motions.Count == 1, "Add an animation at a time");
        wave.blendIn = 0f;
        controller.Seek(0.5f);
        controller.Evaluate();
        Near(Mathf.DeltaAngle(0f, arm.localEulerAngles.z), 45f, 1.5f, "Half way through Wave the arm is raised 45 degrees");
        controller.Seek(1.5f);
        controller.Evaluate();
        Near(Mathf.DeltaAngle(0f, arm.localEulerAngles.z), 0f, 0.5f, "After a one-shot animation the model returns to its rest pose");

        controller.Seek(0.5f);
        int armIndex = Array.IndexOf(puppet.nodes, arm);
        Require(armIndex > 0, "Arm is one of the set's bones");
        var bone = ui.GetOrCreateBone(set.id, -1, armIndex);
        Require(bone.additive, "New animation-set bones are offsets");
        bone.rotation.defaultValue = Quaternion.Euler(0f, 0f, 10f);
        controller.Evaluate();
        Near(Mathf.DeltaAngle(0f, arm.localEulerAngles.z), 55f, 1.5f, "A posed bone adds to the animation");

        var lift = ui.AddMotion(set.id, "FilmLift", 1f);
        lift.blendIn = 0.5f;
        controller.Seek(1.25f);
        controller.Evaluate();
        Near(body.localPosition.y, 0.0625f, 0.01f, "Lift fades in from the rest pose");
        wave.duration = 3f;
        controller.Evaluate();
        Near(Mathf.DeltaAngle(0f, arm.localEulerAngles.z), 21.25f, 2f, "Lift crossfades with the still-looping Wave");
        Near(body.localPosition.y, 0.0625f, 0.01f, "Crossfade keeps the new animation's half");

        set.tint.Default = new Color(1f, 0.5f, 0.25f, 1f);
        controller.Evaluate();
        Require(controller.Playback.TryGetTint(set.id, out var tint) && Mathf.Abs(tint.g - 0.5f) < 0.01f && Mathf.Abs(tint.b - 0.25f) < 0.01f, "Tint applies to the model: " + tint);
        set.tint.Default = Color.white;
        controller.Evaluate();
        Require(!controller.Playback.TryGetTint(set.id, out _), "White tint clears the override");

        set.rootPosition.SetKey(0.2f, new Vector3(0f, 0f, 4f));
        p.ShiftPuppet(set, 2f);
        Require(Mathf.Approximately(set.visibleFrom, 2f) && Mathf.Approximately(wave.start, 2f) && Mathf.Approximately(lift.start, 3f), "Shift moves visibility and animations");
        Require(Mathf.Approximately(set.rootPosition.x.keys[0].t, 2.2f), "Shift moves keys");
        p.ShiftPuppet(set, -2f);

        var tabField = typeof(FilmEditorUI).GetField("tab", BindingFlags.NonPublic | BindingFlags.Instance);
        tabField.SetValue(ui, Enum.Parse(tabField.FieldType, "Clips"));
        ui.Select(FilmSelection.Of(FilmSelectionKind.Puppet, set.id));
        for (int i = 0; i < 3; i++) yield return null;
        Require(ui.timeline.TryGetItemRect(set.id, out var setRect) && setRect.width > 20f, "Animation set bar in the clip editor");
        bool waveDrawn = ui.timeline.TryGetItemRect(wave.id, out var waveRect);
        bool liftDrawn = ui.timeline.TryGetItemRect(lift.id, out var liftRect);
        Require(waveDrawn && liftDrawn, "Animation bars in the clip editor");
        Require(liftRect.x > waveRect.x, "Animations sit at their times");

        foreach (var tabName in new[] { "Clips", "Graph" })
        {
            tabField.SetValue(ui, Enum.Parse(tabField.FieldType, tabName));
            foreach (var selection in new[] { FilmSelection.Of(FilmSelectionKind.Puppet, set.id), FilmSelection.Of(FilmSelectionKind.Motion, wave.id), FilmSelection.Of(FilmSelectionKind.Node, set.id, -1, armIndex) })
            {
                ui.Select(selection);
                for (int i = 0; i < 3; i++) yield return null;
            }
        }
        tabField.SetValue(ui, Enum.Parse(tabField.FieldType, "Clips"));

        controller.Seek(0.5f);
        var right = ui.timeline.SplitMotion(set, wave);
        Require(right != null && set.motions.Count == 3, "Split an animation");
        Near(right.clipOffset, 0.5f, 1e-3f, "The right half continues where the left stopped");
        Near(wave.duration, 0.5f, 1e-3f, "The left half ends at the split");
        controller.Seek(0.75f);
        controller.Evaluate();
        Near(Mathf.DeltaAngle(0f, arm.localEulerAngles.z), 67.5f + 10f, 2f, "A split animation plays on unchanged");
        ui.Select(FilmSelection.Of(FilmSelectionKind.Motion, right.id));
        ui.DeleteSelection();
        Require(set.motions.Count == 2, "Delete an animation");
        ui.Select(FilmSelection.Of(FilmSelectionKind.Puppet, set.id));
        ui.DuplicateSelection();
        Require(p.puppets.Count == 2 && p.puppets[1].motions.Count == 2 && p.bones.Count(b => b.ownerId == p.puppets[1].id) == 1, "Duplicate a set with its animations and pose");
        ui.DeleteSelection();
        Require(p.puppets.Count == 1, "Delete the copy");
        for (int i = 0; i < 2; i++) yield return null;

        ui.Select(FilmSelection.Of(FilmSelectionKind.Puppet, set.id));
        Pass();
        currentCase = "editor ui";
    }


    IEnumerator BonePicking(FilmmakerController controller)
    {
        currentCase = "the bones of an animation set can be picked and posed";
        var ui = controller.UI;
        var view = ui.viewport;
        var p = controller.Project;
        window = FindOwnWindow();
        Require(window != IntPtr.Zero, "Player window not found");
        var rig = new GameObject("PickRig");
        var hips = new GameObject("Hips").transform;
        hips.SetParent(rig.transform, false);
        var arm = new GameObject("Arm").transform;
        arm.SetParent(hips, false);
        arm.localPosition = new Vector3(0f, 1f, 0f);
        var hat = GameObject.CreatePrimitive(PrimitiveType.Cube);
        hat.name = "Hat";
        Object.Destroy(hat.GetComponent<Collider>());
        hat.transform.SetParent(arm, false);
        hat.transform.localPosition = new Vector3(0.05f, 0f, 0f);
        hat.transform.localScale = Vector3.one * 0.08f;
        var bodyObject = new GameObject("Body");
        bodyObject.transform.SetParent(rig.transform, false);
        var skin = bodyObject.AddComponent<SkinnedMeshRenderer>();
        var mesh = Object.Instantiate(hat.GetComponent<MeshFilter>().sharedMesh);
        var weights = new BoneWeight[mesh.vertexCount];
        for (int i = 0; i < weights.Length; i++) weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
        mesh.boneWeights = weights;
        mesh.bindposes = new[] { hips.worldToLocalMatrix * bodyObject.transform.localToWorldMatrix, arm.worldToLocalMatrix * bodyObject.transform.localToWorldMatrix };
        skin.sharedMesh = mesh;
        skin.bones = new[] { hips, arm };
        skin.rootBone = hips;
        skin.sharedMaterial = hat.GetComponent<Renderer>().sharedMaterial;
        bool gizmos = controller.ShowGizmos;
        var keepView = (controller.ViewMode, p.view.workCameraPosition, p.view.workCameraEuler);
        FilmPuppetData set = null;
        try
        {
            set = controller.AddPuppet("test:pickrig", "Pick Rig", rig, FilmTrackKind.Npc);
            Require(set != null, "Animation set from a rig");
            var puppet = controller.Playback.FindPuppet(set.id, -1);
            Require(puppet != null, "The rig's puppet");
            var pArm = puppet.root.transform.Find("Hips/Arm");
            var pHat = puppet.root.transform.Find("Hips/Arm/Hat");
            int armIndex = Array.IndexOf(puppet.nodes, pArm), hatIndex = Array.IndexOf(puppet.nodes, pHat);
            int hipsIndex = Array.IndexOf(puppet.nodes, puppet.root.transform.Find("Hips"));
            int bodyIndex = Array.IndexOf(puppet.nodes, puppet.root.transform.Find("Body"));
            Require(armIndex > 0 && hatIndex > 0 && hipsIndex > 0 && bodyIndex > 0, "The puppet keeps the rig's hierarchy");
            Require(puppet.isBone != null && puppet.isBone[hipsIndex] && puppet.isBone[armIndex] && !puppet.isBone[hatIndex] && !puppet.isBone[bodyIndex],
                "Only the skin's bones count as bones");

            controller.ViewMode = FilmViewMode.Work;
            p.view.workCameraPosition = new Vector3(40f, 3003f, 0f);
            p.view.workCameraEuler = Vector3.zero;
            set.rootPosition.Default = new Vector3(40f, 3002.2f, 4f);
            set.rootRotation.defaultValue = Quaternion.identity;
            controller.ShowGizmos = false;
            controller.Seek(0.1f);
            controller.Evaluate();
            ui.Select(FilmSelection.Of(FilmSelectionKind.Puppet, set.id));
            for (int i = 0; i < 4; i++) yield return null;
            bool hatSeen = view.Project(pHat.position, out var hatPoint);
            bool armSeen = view.Project(pArm.position, out var armPoint);
            Require(hatSeen && armSeen, "The arm is in view");
            Require((hatPoint - armPoint).magnitude > 2f && (hatPoint - armPoint).magnitude < 12f, $"The hat sits a few pixels from the arm bone ({(hatPoint - armPoint).magnitude:0.0})");

            yield return Click(hatPoint);
            Require(ui.selection.kind == FilmSelectionKind.Node && ui.selection.id == set.id && ui.selection.node == armIndex,
                $"Clicking near the arm picks the arm bone (picked {ui.selection.kind} node {ui.selection.node}, arm {armIndex}, hat {hatIndex})");

            var bone = ui.GetOrCreateBone(set.id, -1, armIndex);
            bone.rotation.defaultValue = Quaternion.Euler(0f, 0f, 30f);
            controller.Evaluate();
            Near(Mathf.DeltaAngle(0f, pArm.localEulerAngles.z), 30f, 1f, "The picked bone turns");
        }
        finally
        {
            controller.ShowGizmos = gizmos;
            (controller.ViewMode, p.view.workCameraPosition, p.view.workCameraEuler) = keepView;
            if (set != null)
            {
                ui.Select(FilmSelection.Of(FilmSelectionKind.Puppet, set.id));
                ui.DeleteSelection();
            }
            Object.Destroy(rig);
        }
        for (int i = 0; i < 3; i++) yield return null;
        Require(set == null || p.FindPuppet(set.id) == null, "The rig's set is deleted again");
        Pass();
        currentCase = "editor ui";
    }


    IEnumerator ViewportGizmo(FilmmakerController controller)
    {
        currentCase = "viewport gizmos line up with the picture and drag along their axis";
        var ui = controller.UI;
        var view = ui.viewport;
        var p = controller.Project;
        controller.ViewMode = FilmViewMode.Work;
        p.view.workCameraPosition = new Vector3(0f, 3003f, 0f);
        p.view.workCameraEuler = new Vector3(24f, 0f, 0f);
        controller.ShowGizmos = true;
        controller.RecordUndo("Add Light");
        var light = controller.AddLight(LightType.Point);
        var start = new Vector3(0.4f, 3000.3f, 6f);
        light.position.Default = start;
        ui.autoKey = false;
        ui.Select(FilmSelection.Of(FilmSelectionKind.Light, light.id));
        view.gizmoMode = FilmViewportView.GizmoMode.Move;
        view.gizmoLocal = false;
        PostMessage(window, WM_MOUSEMOVE, IntPtr.Zero, Point(new Vector2(5f, Screen.height - 5f)));
        for (int i = 0; i < 5; i++) yield return null;

        var cam = controller.Scene.Camera;
        Require(cam != null, "Film camera");
        Require(view.Project(start, out var projected), "Light in front of the camera");
        var screenPoint = cam.WorldToScreenPoint(start);
        var expected = new Vector2(screenPoint.x, Screen.height - screenPoint.y);
        Require((projected - expected).magnitude < 1.5f, $"Gizmos project like the camera renders: {projected} vs {expected}");

        bool xDrawn = view.TryGetGizmoHandlePoint(0, out var xHandle);
        bool yDrawn = view.TryGetGizmoHandlePoint(1, out var yHandle);
        Require(xDrawn && yDrawn, "Gizmo handles");
        Require(xHandle.x > projected.x + 20f && Mathf.Abs(xHandle.y - projected.y) < 3f, "World X points right on screen: " + xHandle);
        Require(yHandle.y < projected.y - 20f, "World Y points up on screen: " + yHandle);
        yield return new WaitForEndOfFrame();
        var screen = ScreenCapture.CaptureScreenshotAsTexture();
        var xColor = FindColorNear(screen, xHandle, 3, c => c.r > 0.75f && c.g < 0.5f && c.b < 0.5f, out bool xFound);
        var yColor = FindColorNear(screen, yHandle, 3, c => c.g > 0.75f && c.r < 0.55f && c.b < 0.5f, out bool yFound);
        var mirrored = new Vector2(yHandle.x, 2f * projected.y - yHandle.y);
        FindColorNear(screen, mirrored, 2, c => c.g > 0.75f && c.r < 0.55f && c.b < 0.5f, out bool mirroredFound);
        Object.Destroy(screen);
        Require(xFound, $"The red X arrow is drawn where it projects, saw {xColor} at {xHandle}");
        Require(yFound, $"The green Y arrow is drawn where it projects, saw {yColor} at {yHandle}");
        Require(!mirroredFound, "Nothing is drawn at the vertically mirrored spot");

        Require(view.HitGizmo(xHandle, out int handle) && handle == 0, "The X arrow is under its handle point");
        view.Project(start + Vector3.right, out var oneMeter);
        float pixelsPerMeter = (oneMeter - projected).magnitude;
        var axisOnScreen = (xHandle - projected).normalized;
        yield return Drag(xHandle, xHandle + axisOnScreen * 60f);
        var moved = light.position.Evaluate(controller.Playhead);
        Require(!view.IsManipulating, "Releasing the mouse ends the drag");
        Near(moved.y, start.y, 1e-3f, "Dragging X keeps Y");
        Near(moved.z, start.z, 1e-3f, "Dragging X keeps Z");
        Near(moved.x - start.x, 60f / pixelsPerMeter, 0.25f * 60f / pixelsPerMeter, "The light follows the mouse along X");

        view.gizmoMode = FilmViewportView.GizmoMode.Rotate;
        for (int i = 0; i < 3; i++) yield return null;
        Require(view.Project(moved, out var center), "Light still on screen");
        Require(view.TryGetGizmoHandlePoint(1, out var ringPoint) && view.HitGizmo(ringPoint, out int ring) && ring == 1, "The Y ring is under its handle point");
        var before = light.rotation.Evaluate(controller.Playhead);
        var radial = (ringPoint - center).normalized;
        var tangent = new Vector2(-radial.y, radial.x);
        yield return Drag(ringPoint, ringPoint + tangent * 50f);
        var after = light.rotation.Evaluate(controller.Playhead);
        (after * Quaternion.Inverse(before)).ToAngleAxis(out float angle, out var rotationAxis);
        Require(angle > 5f && Mathf.Abs(Vector3.Dot(rotationAxis.normalized, Vector3.up)) > 0.98f, $"Dragging the Y ring turns around Y only: {angle} degrees about {rotationAxis}");
        view.gizmoMode = FilmViewportView.GizmoMode.Move;
        ui.autoKey = true;
        ui.Select(default);
        p.lights.Remove(light);
        Pass();
        currentCase = "editor ui";
    }


    IEnumerator SoundImports(FilmmakerController controller)
    {
        currentCase = "import sounds from a file or from the game";
        var ui = controller.UI;
        var p = controller.Project;

        string picked = Path.Combine(work, "explorer-pick.wav");
        WriteTone(picked, 0.3f, 330f);
        FilmFileDialog.Responder = (kind, title) => kind == FilmFileDialog.Kind.Open ? picked : null;
        int count = p.sounds.Count;
        ui.ImportSoundFromFile();
        for (int i = 0; i < 3; i++) yield return null;
        Require(p.sounds.Count == count + 1 && p.sounds[count].name == "explorer-pick", "File > Import Sound from File imports what Explorer picked");

        ui.OpenGameSoundImport();
        Require(ui.OpenDialog == "ImportSound", "Import Sound from GPhys opens the list");
        for (int i = 0; i < 3; i++) yield return null;
        var listed = ui.ListedBundleSounds;
        int toneIndex = -1;
        for (int i = 0; i < listed.Count; i++) if (listed[i].name == tone.name) { toneIndex = i; break; }
        Require(toneIndex >= 0, $"Loaded game sounds are listed ({listed.Count} found)");
        Require(listed.Any(s => s.name == compressedTone.name), "Sounds referenced by the scene are listed");
        ui.ImportBundleSound(listed[toneIndex]);
        Require(p.sounds.Count == count + 2, "A readable game sound imports at once");
        var direct = FilmWavData.Load(Path.Combine(controller.ProjectFolder, p.sounds[count + 1].file));
        Near(direct.Length, tone.length, 0.02f, "Imported game sound keeps its length");

        FilmSoundClip captured = null;
        bool finished = false;
        Require(controller.ImportAudioClip(compressedTone, "compressed tone", s => { captured = s; finished = true; }), "Capture starts");
        var watch = Stopwatch.StartNew();
        while (!finished && watch.Elapsed.TotalSeconds < 8) yield return null;
        Require(finished && captured != null, "Compressed sound captured within its length");
        var wav = FilmWavData.Load(Path.Combine(controller.ProjectFolder, captured.file));
        Require(wav.Length > 0.8f && wav.Length < 1.6f, "Captured length " + wav.Length);
        Require(Rms(wav, 0.1, 0.7) > 0.1f, "Captured sound is not silent");
        ui.Select(default);
        FilmFileDialog.Responder = (kind, title) => null;
        Pass();
        currentCase = "editor ui";
    }


    private IntPtr FindDialog(string title)
    {
        uint pid = (uint)Process.GetCurrentProcess().Id;
        IntPtr found = IntPtr.Zero;
        var text = new StringBuilder(256);
        EnumWindows((hWnd, _) =>
        {
            GetWindowThreadProcessId(hWnd, out uint owner);
            if (owner != pid || !IsWindowVisible(hWnd)) return true;
            var name = new StringBuilder(64);
            GetClassName(hWnd, name, name.Capacity);
            if (name.ToString() != "#32770") return true;
            text.Length = 0;
            GetWindowText(hWnd, text, text.Capacity);
            if (title != null && text.ToString() != title) return true;
            found = hWnd;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    IEnumerator NativeDialogs(FilmmakerController controller)
    {
        currentCase = "Explorer dialogs open over the game without freezing it";
        FilmFileDialog.Responder = null;
        Require(FilmFileDialog.FindGameWindow() == window, "The dialogs are owned by the game window");
        foreach (var kind in new[] { FilmFileDialog.Kind.Open, FilmFileDialog.Kind.Save, FilmFileDialog.Kind.Folder })
        {
            string title = "FilmTest " + kind;
            bool called = false;
            string answer = "unset";
            Action<string> done = r => { called = true; answer = r; };
            bool shown = kind == FilmFileDialog.Kind.Open ? FilmFileDialog.OpenFile(title, work, done, ("Sounds", "*.wav"))
                : kind == FilmFileDialog.Kind.Save ? FilmFileDialog.SaveFile(title, work, "My Movie", null, done)
                : FilmFileDialog.PickFolder(title, work, done);
            Require(shown && FilmFileDialog.Busy, kind + " dialog starts");
            Require(!FilmFileDialog.OpenFile("second", work, _ => { }), "Only one dialog at a time");
            int frames = Time.frameCount;
            var watch = Stopwatch.StartNew();
            IntPtr dialog = IntPtr.Zero;
            while (dialog == IntPtr.Zero && watch.Elapsed.TotalSeconds < 15)
            {
                dialog = FindDialog(kind == FilmFileDialog.Kind.Folder ? null : title);
                yield return null;
            }
            Require(dialog != IntPtr.Zero, kind + " dialog appeared");
            Require(GetWindow(dialog, GW_OWNER) == window, kind + " dialog sits on the game window");
            for (int i = 0; i < 5; i++) yield return null;
            Require(Time.frameCount - frames > 5, "The game keeps running while a dialog is open");
            PostMessage(dialog, WM_COMMAND, (IntPtr)2, IntPtr.Zero);
            watch.Restart();
            while (!called && watch.Elapsed.TotalSeconds < 5) yield return null;
            if (!called)
            {
                PostMessage(dialog, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                watch.Restart();
                while (!called && watch.Elapsed.TotalSeconds < 5) yield return null;
            }
            Require(called && answer == null && !FilmFileDialog.Busy, kind + " dialog cancels cleanly, got " + (answer ?? "null"));
        }
        Require(FilmEditorUI.ProjectFolderFromSavePath(@"C:\a\My Movie") == @"C:\a\My Movie" &&
                FilmEditorUI.ProjectFolderFromSavePath(@"C:\a\Old\project.json") == @"C:\a\Old", "Save As answers map to project folders");
        FilmFileDialog.Responder = (kind, title) => null;
        Pass();
        currentCase = "editor ui";
    }


    IEnumerator RecordBigScene()
    {
        currentCase = "record big scene without swallowing the player";
        var playerObjects = new GameObject("BigPlayerObjects");
        var controllerRoot = new GameObject("BigController");
        controllerRoot.transform.SetParent(playerObjects.transform, false);
        for (int i = 0; i < 40; i++) new GameObject("BigBone" + i).transform.SetParent(controllerRoot.transform, false);
        var rig = new GameObject("BigRig");
        rig.transform.SetParent(playerObjects.transform, false);
        var hand = GameObject.CreatePrimitive(PrimitiveType.Cube);
        hand.name = "BigHand";
        hand.transform.SetParent(rig.transform, false);
        var cache = new GameObject("BigCache");
        cache.transform.SetParent(playerObjects.transform, false);
        for (int i = 0; i < 30; i++) new GameObject("BigPooled" + i).transform.SetParent(cache.transform, false);
        host.ExtraExcludedRoots.Add(controllerRoot.transform);

        var needy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        needy.name = "BigPropNeedy";
        needy.AddComponent<Rigidbody>().isKinematic = true;
        needy.AddComponent<FilmNeedsBody>();
        needy.AddComponent<FilmNeedsNeedy>();
        needy.AddComponent<AudioSource>().playOnAwake = false;
        needy.AddComponent<AudioLowPassFilter>();

        var settings = new FilmRecordSettings { sampleRate = 60, recordPovCamera = false, recordAudioEvents = false, recordLiveMix = false, scanInterval = 0.1f };
        var recorder = new FilmRecorder(host, settings)
        {
            Filter = go => go.transform.root.name == "BigPlayerObjects" || go.name.StartsWith("BigProp")
        };
        recorder.Begin(Time.realtimeSinceStartupAsDouble, "Big");
        yield return null;

        var sparks = new GameObject("BigSparks");
        sparks.transform.SetParent(hand.transform, false);
        sparks.AddComponent<ParticleSystem>();
        sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial = particle;
        const int PropCount = 200;
        var props = new List<GameObject>();
        for (int i = 0; i < PropCount; i++)
        {
            var prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prop.name = "BigProp" + i;
            prop.transform.position = new Vector3(i % 20, 50f + i / 20, 0f);
            prop.AddComponent<Rigidbody>().isKinematic = true;
            for (int c = 0; c < 8; c++) new GameObject("Part" + c).transform.SetParent(prop.transform, false);
            props.Add(prop);
        }
        var watch = Stopwatch.StartNew();
        int recordedProps = 0;
        while (watch.Elapsed.TotalSeconds < 6.0)
        {
            foreach (var prop in props) prop.transform.position += Vector3.up * 0.01f;
            recorder.Tick(Time.realtimeSinceStartupAsDouble);
            recordedProps = recorder.Recording.tracks.Count(t => t.label.StartsWith("BigProp") && t.label != "BigPropNeedy");
            if (recordedProps == PropCount && watch.Elapsed.TotalSeconds > 1.0) break;
            yield return null;
        }
        Debug.Log("[FilmTest] big scene: " + recorder.Summary());
        double worst = recorder.WorstTickMs;
        var bigTake = recorder.End(Time.realtimeSinceStartupAsDouble);
        var rec = bigTake.recording;
        string labels = string.Join(", ", rec.tracks.Select(t => $"{t.label}({t.nodes.Count})").Take(20));
        Require(!rec.tracks.Exists(t => t.label == "BigPlayerObjects"), "The player hierarchy must not become one track: " + labels);
        Require(!rec.tracks.Exists(t => t.nodes.Exists(n => n.name == "BigController" || n.name.StartsWith("BigBone"))), "Excluded objects were recorded: " + labels);
        var sparkTrack = rec.tracks.Find(t => t.nodes.Exists(n => n.name == "BigSparks"));
        Require(sparkTrack != null && sparkTrack.nodes.Count <= 3, "The spawned particle should be recorded with the rig only: " + labels);
        Require(recordedProps == PropCount, $"All {PropCount} spawned props should be recorded, got {recordedProps}");
        Require(rec.tracks.Exists(t => t.label == "BigPropNeedy"), "The prop with dependent components was recorded");
        Require(bigTake.templates.Values.All(t => t != null && t.GetComponentsInChildren<MonoBehaviour>(true).Length == 0), "Templates keep no scripts");
        Require(worst < 60.0, $"Recording a burst of spawned props hitched for {worst:0.0} ms");

        bigTake.DestroyTemplates();
        host.ExtraExcludedRoots.Clear();
        foreach (var prop in props) Object.Destroy(prop);
        Object.Destroy(needy);
        Object.Destroy(playerObjects);
        yield return null;
        Pass();
    }


    IEnumerator StressLobby()
    {
        currentCase = "record a full Gorilla Tag sized lobby without dropping frames";
        var testHost = (FilmTestHost)host;
        var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var blendMesh = Object.Instantiate(cube);
        blendMesh.name = "StressBlend";
        var deltas = new Vector3[blendMesh.vertexCount];
        for (int s = 0; s < 4; s++)
        {
            for (int v = 0; v < deltas.Length; v++) deltas[v] = Vector3.up * 0.01f * (s + 1);
            blendMesh.AddBlendShapeFrame("shape" + s, 100f, deltas, null, null);
        }
        var stressMat = new Material(Shader.Find("Standard"));
        var world = new GameObject("StressWorld");
        const int Rigs = 10, Bones = 40, Cosmetics = 1400, ActiveCosmetics = 25;
        var rigs = new List<GameObject>();
        var rigBones = new List<Transform[]>();
        var hands = new List<AudioSource>();
        var clip = MakeTone("StressClip", 0.2f, 500f);
        for (int r = 0; r < Rigs; r++)
        {
            var root = new GameObject("StressRig" + r);
            root.transform.position = new Vector3(r * 2f, 0f, 20f);
            var skin = new GameObject("gorilla_new");
            skin.transform.SetParent(root.transform, false);
            var rigRoot = new GameObject("rig");
            rigRoot.transform.SetParent(root.transform, false);
            var bones = new Transform[Bones];
            for (int b = 0; b < Bones; b++)
            {
                var bone = new GameObject("bone" + b).transform;
                bone.SetParent(b % 8 == 0 ? rigRoot.transform : bones[b - 1], false);
                bone.localPosition = new Vector3(0f, 0.05f, 0.01f * (b % 3));
                bones[b] = bone;
            }
            var body = skin.AddComponent<SkinnedMeshRenderer>();
            body.sharedMesh = blendMesh;
            body.bones = bones;
            body.rootBone = bones[0];
            body.sharedMaterial = stressMat;
            var face = new GameObject("face");
            face.transform.SetParent(bones[12], false);
            face.AddComponent<MeshFilter>().sharedMesh = cube;
            face.AddComponent<MeshRenderer>().sharedMaterial = stressMat;
            for (int c = 0; c < Cosmetics; c++)
            {
                var cosmetic = new GameObject("cosmetic" + c);
                cosmetic.SetActive(c < ActiveCosmetics);
                cosmetic.transform.SetParent(bones[c % Bones], false);
                if (c % 14 == 0)
                {
                    var smr = cosmetic.AddComponent<SkinnedMeshRenderer>();
                    smr.sharedMesh = blendMesh;
                    smr.sharedMaterial = stressMat;
                }
                else
                {
                    cosmetic.AddComponent<MeshFilter>().sharedMesh = cube;
                    cosmetic.AddComponent<MeshRenderer>().sharedMaterial = stressMat;
                }
                new GameObject("part").transform.SetParent(cosmetic.transform, false);
            }
            for (int h = 0; h < 2; h++)
            {
                var hand = new GameObject(h == 0 ? "leftHand" : "rightHand").AddComponent<AudioSource>();
                hand.transform.SetParent(bones[h == 0 ? 20 : 30], false);
                hand.playOnAwake = false;
                hand.clip = clip;
                hands.Add(hand);
            }
            rigs.Add(root);
            rigBones.Add(bones);
        }
        for (int g = 0; g < 60; g++)
        {
            var group = new GameObject("StressGroup" + g);
            group.transform.SetParent(world.transform, false);
            for (int i = 0; i < 40; i++)
            {
                var prop = new GameObject("scenery" + i);
                prop.transform.SetParent(group.transform, false);
                prop.transform.localPosition = new Vector3(i, 0f, g);
                prop.AddComponent<MeshFilter>().sharedMesh = cube;
                prop.AddComponent<MeshRenderer>().sharedMaterial = stressMat;
                if (i % 3 == 0) prop.AddComponent<AudioSource>().playOnAwake = false;
                if (i % 12 == 0)
                {
                    var ps = prop.AddComponent<ParticleSystem>();
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    prop.GetComponent<ParticleSystemRenderer>().sharedMaterial = particle;
                }
                if (i == 5) prop.AddComponent<Animator>();
            }
        }
        testHost.StressRigs = rigs;
        FilmAudioPatches.Apply();
        yield return null;

        var settings = new FilmRecordSettings { recordPovCamera = false, recordLiveMix = false, recordMicrophone = false, recordVoices = false };
        var recorder = new FilmRecorder(host, settings) { Filter = go => go.transform.root.name.StartsWith("Stress") };
        double prewarmWorst = 0;
        for (int f = 0; f < 20; f++)
        {
            var pre = Stopwatch.StartNew();
            FilmRecorder.Prewarm(host, settings);
            prewarmWorst = Math.Max(prewarmWorst, pre.Elapsed.TotalMilliseconds);
            yield return null;
        }
        var watch = Stopwatch.StartNew();
        recorder.Begin(Time.realtimeSinceStartupAsDouble, "Stress");
        double beginMs = watch.Elapsed.TotalMilliseconds;
        var ticks = new List<double>();
        var frames = new List<double>();
        watch.Restart();
        var frameWatch = Stopwatch.StartNew();
        int frame = 0;
        while (watch.Elapsed.TotalSeconds < 4.0)
        {
            frame++;
            for (int r = 0; r < Rigs; r++)
            {
                var bones = rigBones[r];
                for (int b = 0; b < Bones; b += 2) bones[b].localRotation = Quaternion.Euler(0f, frame * 3f + b, 0f);
                rigs[r].transform.position += Vector3.right * 0.002f;
            }
            if (frame % 15 == 0) hands[frame / 15 % hands.Count].Play();
            if (frame % 40 == 0) rigBones[frame / 40 % Rigs][frame % Bones].GetChild(0).gameObject.SetActive(frame % 80 == 0);
            var tick = Stopwatch.StartNew();
            recorder.Tick(Time.realtimeSinceStartupAsDouble);
            double ms = tick.Elapsed.TotalMilliseconds;
            if (watch.Elapsed.TotalSeconds > 1.0) ticks.Add(ms);
            yield return null;
            if (watch.Elapsed.TotalSeconds > 1.0) frames.Add(frameWatch.Elapsed.TotalMilliseconds);
            frameWatch.Restart();
        }
        watch.Restart();
        var take = recorder.End(Time.realtimeSinceStartupAsDouble);
        double endMs = watch.Elapsed.TotalMilliseconds;
        ticks.Sort();
        frames.Sort();
        double avg = ticks.Count > 0 ? ticks.Average() : 0, p95 = ticks.Count > 0 ? ticks[(int)(ticks.Count * 0.95)] : 0, worst = ticks.Count > 0 ? ticks[ticks.Count - 1] : 0;
        double frameP95 = frames.Count > 0 ? frames[(int)(frames.Count * 0.95)] : 0, frameWorst = frames.Count > 0 ? frames[frames.Count - 1] : 0;
        var players = take.recording.tracks.Where(t => t.kind == FilmTrackKind.Player).ToList();
        int nodes = players.Sum(t => t.nodes.Count);
        Debug.Log($"[FilmTest] stress: countdown frames worst {prewarmWorst:0.0} ms, begin {beginMs:0.0} ms, steady tick avg {avg:0.00} / p95 {p95:0.00} / worst {worst:0.00} ms, " +
            $"frames p95 {frameP95:0.0} / worst {frameWorst:0.0} ms, end {endMs:0.0} ms, {players.Count} rigs, {nodes} nodes, " +
            $"{take.recording.tracks.Count} tracks, {take.recording.audioEvents.Count} sounds. {recorder.Summary()}. Spent: {FilmRecorder.ProfileSummary()}");
        Require(players.Count == Rigs, $"Every rig is recorded ({players.Count})");
        Require(take.recording.audioEvents.Count(e => e.clip.StartsWith("StressClip")) >= 10, "Hand sounds are recorded: " + take.recording.audioEvents.Count);
        var faceTrack = players[0];
        Require(faceTrack.nodes.Exists(n => n.name == "face"), "The face is part of the rig's track");
        Require(avg < StressAverageMs && worst < StressWorstMs, $"Recording a full lobby costs {avg:0.00} ms a frame on average and {worst:0.00} ms at worst");
        Require(beginMs < StressBeginMs, $"Starting the take hitched for {beginMs:0} ms");
        Require(prewarmWorst < StressPrewarmMs, $"A countdown frame took {prewarmWorst:0} ms");
        Require(endMs < StressEndMs, $"Stopping the take hitched for {endMs:0} ms");

        take.DestroyTemplates();
        testHost.StressRigs = null;
        foreach (var rig in rigs) Object.Destroy(rig);
        Object.Destroy(world);
        Object.Destroy(blendMesh);
        yield return null;
        Pass();
    }

    private const double StressAverageMs = 4, StressWorstMs = 16, StressBeginMs = 300, StressEndMs = 150, StressPrewarmMs = 60;


    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint command);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
    private const uint GW_OWNER = 4, WM_COMMAND = 0x0111, WM_CLOSE = 0x0010;

    private const uint WM_MOUSEMOVE = 0x0200, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202, WM_RBUTTONDOWN = 0x0204, WM_RBUTTONUP = 0x0205;
    private const uint WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101;
    private IntPtr window;
    private Vector2? lastGuiMouseDown;
    private KeyCode lastGuiKey;

    void OnGUI()
    {
        GUI.depth = -1000;
        if (Event.current.type == EventType.MouseDown) lastGuiMouseDown = Event.current.mousePosition;
        if (Event.current.type == EventType.KeyDown) lastGuiKey = Event.current.keyCode;
    }

    private IntPtr FindOwnWindow()
    {
        uint pid = (uint)Process.GetCurrentProcess().Id;
        IntPtr found = IntPtr.Zero;
        EnumWindows((hWnd, _) =>
        {
            GetWindowThreadProcessId(hWnd, out uint owner);
            if (owner != pid) return true;
            var name = new StringBuilder(64);
            GetClassName(hWnd, name, name.Capacity);
            if (name.ToString() != "UnityWndClass") return true;
            found = hWnd;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    private static IntPtr Point(Vector2 gui) => (IntPtr)(((int)gui.y << 16) | ((int)gui.x & 0xFFFF));

    private IEnumerator Click(Vector2 gui, bool right = false)
    {
        PostMessage(window, WM_MOUSEMOVE, IntPtr.Zero, Point(gui));
        yield return null;
        PostMessage(window, right ? WM_RBUTTONDOWN : WM_LBUTTONDOWN, (IntPtr)(right ? 2 : 1), Point(gui));
        yield return null;
        yield return null;
        PostMessage(window, right ? WM_RBUTTONUP : WM_LBUTTONUP, IntPtr.Zero, Point(gui));
        for (int i = 0; i < 3; i++) yield return null;
    }

    private IEnumerator Drag(Vector2 from, Vector2 to, int steps = 8)
    {
        PostMessage(window, WM_MOUSEMOVE, IntPtr.Zero, Point(from));
        yield return null;
        PostMessage(window, WM_LBUTTONDOWN, (IntPtr)1, Point(from));
        yield return null;
        yield return null;
        for (int i = 1; i <= steps; i++)
        {
            PostMessage(window, WM_MOUSEMOVE, (IntPtr)1, Point(Vector2.Lerp(from, to, i / (float)steps)));
            yield return null;
        }
        PostMessage(window, WM_LBUTTONUP, IntPtr.Zero, Point(to));
        for (int i = 0; i < 3; i++) yield return null;
    }

    private IEnumerator Key(int virtualKey)
    {
        PostMessage(window, WM_KEYDOWN, (IntPtr)virtualKey, (IntPtr)1);
        yield return null;
        PostMessage(window, WM_KEYUP, (IntPtr)virtualKey, (IntPtr)unchecked((int)0xC0000001));
        for (int i = 0; i < 3; i++) yield return null;
    }

    IEnumerator UiClicks(FilmmakerController controller)
    {
        currentCase = "editor menus, dialogs and context menus take clicks";
        var ui = controller.UI;
        window = FindOwnWindow();
        Require(window != IntPtr.Zero, "Player window not found");
        Require(Screen.width >= 1000 && Screen.height >= 600, $"Window too small for the editor layout: {Screen.width}x{Screen.height}");
        var tabField = typeof(FilmEditorUI).GetField("tab", BindingFlags.NonPublic | BindingFlags.Instance);
        tabField.SetValue(ui, Enum.Parse(tabField.FieldType, "Clips"));
        ui.hideUI = false;
        ui.Select(default);
        for (int i = 0; i < 3; i++) yield return null;

        Require(ui.TryGetMenuHeader("File", out var fileHeader), "File menu header drawn");
        lastGuiMouseDown = null;
        yield return Click(fileHeader.center);
        Require(lastGuiMouseDown.HasValue, "No mouse input reached the player window");
        Require((lastGuiMouseDown.Value - fileHeader.center).magnitude < 3f, $"Posted click landed at {lastGuiMouseDown.Value}, expected {fileHeader.center}");
        Require(ui.OpenMenu == "File", "Clicking File opens the menu");
        var importItem = new Vector2(ui.MenuRect.x + 40f, ui.MenuRect.y + 3f + 6 * 22f + 10f);
        yield return Click(importItem);
        Require(ui.OpenMenu == null && ui.OpenDialog == "ImportSound", "File > Import Sound from GPhys opens its dialog, got " + (ui.OpenDialog ?? "nothing"));

        var selectionBefore = ui.selection;
        yield return Click(ui.viewport.Frame.center);
        Require(ui.OpenDialog == "ImportSound" && ui.selection.Equals(selectionBefore), "Clicks inside a dialog stay in the dialog");
        lastGuiKey = KeyCode.None;
        PostMessage(window, WM_KEYDOWN, (IntPtr)0x1B, (IntPtr)1);
        for (int i = 0; i < 3; i++) yield return null;
        bool editorSawKey = ui.held.Contains(KeyCode.Escape);
        PostMessage(window, WM_KEYUP, (IntPtr)0x1B, (IntPtr)unchecked((int)0xC0000001));
        for (int i = 0; i < 3; i++) yield return null;
        if (lastGuiKey == KeyCode.Escape) Require(ui.OpenDialog == null, $"Escape closes the dialog (editor saw the key: {editorSawKey}, focus {GUIUtility.keyboardControl})");
        else Debug.LogWarning("[FilmTest] Posted key messages do not reach IMGUI in this window; Escape was not tested.");
        if (ui.OpenDialog != null)
        {
            var cancel = ui.DialogCancelRect;
            Require(cancel.width > 10f && cancel.height > 10f, "Dialog Cancel button drawn: " + cancel);
            yield return Click(cancel.center);
        }
        Require(ui.OpenDialog == null, "Cancel closes the dialog");

        Require(ui.TryGetMenuHeader("Edit", out var editHeader), "Edit menu header drawn");
        yield return Click(editHeader.center);
        Require(ui.OpenMenu == "Edit", "Clicking Edit opens the menu");
        yield return Click(new Vector2(ui.viewport.Frame.xMax - 30f, ui.viewport.Frame.yMax - 30f));
        Require(ui.OpenMenu == null && ui.selection.Equals(selectionBefore), "Clicking away closes the menu and does nothing else");

        var clip = controller.Project.clips[0];
        Require(ui.timeline.TryGetItemRect(clip.id, out var clipRect), "Clip drawn in the clip editor");
        Require(clip.visible, "Clip starts visible");
        yield return Click(clipRect.center, right: true);
        Require(ui.PopupOpen, "Right-clicking a clip opens its menu");
        var hideItem = new Vector2(ui.PopupRect.x + 40f, ui.PopupRect.y + 3f + 1 * 22f + 10f);
        yield return Click(hideItem);
        Require(!ui.PopupOpen && !clip.visible, "The clip menu's Hide item hides the clip");
        clip.visible = true;
        Pass();
        currentCase = "editor ui";
    }
}

[RequireComponent(typeof(Rigidbody))]
public sealed class FilmNeedsBody : MonoBehaviour { }

[RequireComponent(typeof(FilmNeedsBody))]
public sealed class FilmNeedsNeedy : MonoBehaviour { }

public sealed class FilmTestFixer : MonoBehaviour { }

public sealed class FilmTestMicrophone : IFilmMicrophone
{
    public const int Rate = 48000;
    public bool Started, Stopped;
    private readonly Stopwatch clock = new Stopwatch();
    private long written;

    public bool Start(out int frequency, out string error)
    {
        Started = true;
        clock.Restart();
        frequency = Rate;
        error = null;
        return true;
    }

    public void Read(List<float> into)
    {
        long until = (long)(clock.Elapsed.TotalSeconds * Rate);
        for (; written < until; written++)
        {
            double t = written / (double)Rate;
            bool speaking = (t >= 0.2 && t < 0.8) || (t >= 2.6 && t < 3.1);
            into.Add(speaking ? (float)Math.Sin(t * 300.0 * 2.0 * Math.PI) * 0.3f : 0f);
        }
    }

    public void Stop() => Stopped = true;
}

public sealed class FilmTestHost : FilmDefaultHost
{
    public GameObject ProceduralSurface, PairActor, PairBody;

    public IFilmMicrophone Microphone;
    public Transform MyHead, TheirHead;
    public AudioSource Speaker;

    public override void CollectVoices(List<FilmVoiceSource> voices)
    {
        if (Speaker != null) voices.Add(new FilmVoiceSource { id = "speaker", label = "Them", speaker = Speaker, anchor = TheirHead });
        if (Microphone != null) voices.Add(new FilmVoiceSource { id = "local", label = "You", local = true, microphone = Microphone, anchor = MyHead });
    }

    public override bool IsVoiceSpeaker(AudioSource source) => source != null && source == Speaker;

    public bool VR, Gesture;
    public int ShowingOn, ShowingOff;
    public override bool IsVR => VR;
    public override bool RecordGestureHeld => Gesture;

    public override void SetEditorShowing(bool showing)
    {
        if (showing) ShowingOn++;
        else ShowingOff++;
    }


    public string GibReason;
    public bool FailGib;
    public GameObject GibPlayerObject;
    public int Gibs, GibEnds;
    public readonly List<GameObject> Pieces = new List<GameObject>();
    public SkinnedMeshRenderer GibSkin;

    public override string GibUnavailableReason => GibReason;

    public List<GameObject> StressRigs;

    public override void CollectCandidates(List<FilmCandidate> candidates)
    {
        base.CollectCandidates(candidates);
        if (PairActor) candidates.Add(new FilmCandidate { root = PairActor, kind = FilmTrackKind.Npc, label = "Actor" });
        if (PairBody) candidates.Add(new FilmCandidate { root = PairBody, kind = FilmTrackKind.Ragdoll, label = "Body" });
        if (ProceduralSurface != null) candidates.Add(new FilmCandidate { root = ProceduralSurface, kind = FilmTrackKind.Effect, label = "Procedural gel" });
        if (StressRigs != null)
            foreach (var rig in StressRigs)
                if (rig != null) candidates.Add(new FilmCandidate { root = rig, kind = FilmTrackKind.Player, label = rig.name, sourceKey = "", forceActive = new[] { "gorilla_new", "rig" } });
        if (GibPlayerObject != null)
            candidates.Add(new FilmCandidate { root = GibPlayerObject, kind = FilmTrackKind.Player, label = "Tester", sourceKey = "testplayer" });
    }

    public override bool GibPlayer(GameObject player, FilmGib gib, out string error)
    {
        error = GibReason;
        if (error != null) return false;
        if (FailGib)
        {
            error = "the test said no";
            return false;
        }
        Gibs++;
        if (GibSkin != null && GibSkin.sharedMesh != null)
        {
            var cut = Object.Instantiate(GibSkin.sharedMesh);
            cut.name = "cut " + Gibs;
            GibSkin.sharedMesh = cut;
        }
        foreach (var r in player.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = true;
        for (int i = 0; i < 3; i++)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "TestGib" + i;
            piece.transform.localScale = Vector3.one * 0.2f;
            piece.transform.position = player.transform.position + Vector3.up * (0.5f + i * 0.25f);
            piece.AddComponent<Rigidbody>().linearVelocity = new Vector3(i - 1f, 3f, 0.5f);
            Pieces.Add(piece);
        }
        return true;
    }

    public override void EndGibs()
    {
        GibEnds++;
        foreach (var piece in Pieces) if (piece != null) Object.Destroy(piece);
        Pieces.Clear();
        if (GibPlayerObject != null)
            foreach (var r in GibPlayerObject.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = false;
    }


    public GameObject LampSource;
    public int Prepared;
    public float LastPoseT = -1f, LastSince, LastOn;
    public AudioClip SwitchClip, LoopClip;

    public override void ListSpecialSets(List<FilmSpecialSet> sets) => sets.Add(new FilmSpecialSet { key = "test:lamp", label = "Lamp Robot" });

    public override bool TryGetSpecialSetSource(string key, out FilmCandidate source, out string error)
    {
        if (key == "test:lamp" && LampSource != null)
        {
            source = new FilmCandidate { root = LampSource, kind = FilmTrackKind.Npc, label = "Lamp Robot", sourceKey = key, forceActive = new[] { "HiddenPart" } };
            error = null;
            return true;
        }
        return base.TryGetSpecialSetSource(key, out source, out error);
    }

    public override void PreparePuppet(FilmPuppetData data, GameObject root)
    {
        if (data.sourceKey != "test:lamp") return;
        Prepared++;
        var lamp = new GameObject("Lamp");
        lamp.transform.SetParent(root.transform, false);
        lamp.AddComponent<Light>().enabled = false;
    }

    public override void PosePuppet(FilmPuppetData data, GameObject root, float t)
    {
        if (data.sourceKey != "test:lamp") return;
        var sw = data.FindSwitch("Lamp");
        bool on = sw != null && sw.StateAt(t, out LastSince, out LastOn);
        LastPoseT = t;
        var lamp = root.transform.Find("Lamp");
        if (lamp != null) lamp.GetComponent<Light>().enabled = on;
    }

    public override string[] PuppetSwitches(FilmPuppetData data) => data.sourceKey == "test:lamp" ? new[] { "Lamp" } : Array.Empty<string>();

    public override AudioClip PuppetSwitchSound(FilmPuppetData data, string switchName, string cue) =>
        data.sourceKey != "test:lamp" ? null : cue == "loop" ? LoopClip : SwitchClip;
}
