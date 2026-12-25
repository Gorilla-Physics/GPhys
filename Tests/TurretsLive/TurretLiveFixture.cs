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

// Editor-only: runs the real FloorTurret / CeilingTurret / GroundTurret / CombineCamera code in play mode against a
// walking capsule "gorilla", records a video and measures how smoothly each one aims.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GPhys;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class TurretLiveFixture
{
    const string Key = "TurretLiveFixture.Run";
    const int W = 640, H = 400;
    static Camera camera;
    static Texture2D pixels;
    static int frames;
    static string error;
    static readonly StringBuilder report = new();
    static readonly List<string> failures = new();

    public static void Run()
    {
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            Check();
        };
    }

    static void Expect(bool ok, string what)
    {
        string line = (ok ? "ok   " : "FAIL ") + what;
        report.AppendLine(line);
        Debug.Log("[turret live] " + line);
        if (!ok) failures.Add(what);
    }

    static void Note(string what) { report.AppendLine("     " + what); Debug.Log("[turret live] " + what); }

    static async Awaitable Step(int count = 1, Action each = null)
    {
        for (int i = 0; i < count; i++)
        {
            await Awaitable.NextFrameAsync();
            if (error != null) throw new Exception(error);
            each?.Invoke();
            camera.Render();
            RenderTexture.active = camera.targetTexture;
            pixels.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes("LiveFrames/f" + frames++.ToString("D5") + ".png", pixels.EncodeToPNG());
        }
    }

    static GameObject Box(Vector3 pos, Vector3 size, Color c)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.position = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = FxStand.Unlit(c);
        return g;
    }

    static T Spawn<T>(string prefab, Vector3 pos, Quaternion rot) where T : GNPC
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/" + prefab + ".prefab");
        if (!p) throw new Exception("missing prefab " + prefab);
        var go = Object.Instantiate(p, pos, rot);
        go.name = prefab;
        return go.AddComponent<T>();
    }

    static Transform Find(GNPC npc, string name) => npc.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

    sealed class AimTrack
    {
        readonly Transform muzzle; readonly Transform target; readonly string label;
        Vector3 last; bool has;
        readonly List<float> turns = new(), offs = new();
        public AimTrack(Transform muzzle, Transform target, string label) { this.muzzle = muzzle; this.target = target; this.label = label; }
        public Func<bool> When;
        public void Sample()
        {
            if (!muzzle) return;
            if (When != null && !When()) { has = false; return; }
            var f = muzzle.forward;
            if (has) turns.Add(Vector3.Angle(last, f));
            last = f; has = true;
            if (target) offs.Add(Vector3.Angle(f, AGruntAim(target) - muzzle.position));
        }
        static Vector3 AGruntAim(Transform t) => t.GetComponentInChildren<Collider>() is Collider c ? c.bounds.center : t.position;
        public (float maxTurn, float jumpy, float meanOff, float minOff) Report()
        {
            if (turns.Count == 0) return (0, 0, 0, 0);
            var moving = turns.Where(t => t > .05f).ToList();
            float mean = moving.Count > 0 ? moving.Average() : 0f;
            float jumpy = moving.Count > 0 ? moving.Count(t => t > 3f * mean) / (float)moving.Count : 0f;
            var r = (turns.Max(), jumpy, offs.Count > 0 ? offs.Average() : 0f, offs.Count > 0 ? offs.Min() : 0f);
            Note($"{label}: max turn/frame {r.Item1:F1} deg, stepping frames {r.Item2:P0}, mean off-target {r.Item3:F1} deg, best {r.Item4:F1} deg, moving frames {moving.Count}/{turns.Count}");
            return r;
        }
    }

    static readonly StringBuilder trace = new();
    static object Field(object o, string name) => o?.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.GetValue(o);
    static string Yp(Vector3 d) => $"{Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg,7:F1}/{Mathf.Asin(Mathf.Clamp(d.normalized.y, -1, 1)) * Mathf.Rad2Deg,6:F1}";
    static void Trace(GNPC npc, Transform target)
    {
        var yaw = Field(npc, "m_poseAim_Yaw"); var pitch = Field(npc, "m_poseAim_Pitch");
        string P(object pose) => pose == null ? "-" : $"{(float)pose.GetType().GetProperty("Value").GetValue(pose),7:F1}~{(float)Field(pose, "shown"),7:F1}";
        var eyes = Find(npc, "eyes");
        var goal = Field(npc, "m_vecGoalAngles");
        trace.AppendLine($"{frames,5} {npc.GetType().Name,-13} {npc.GetCurrentState(),-15} yaw {P(yaw)} pitch {P(pitch)} gun {Yp(eyes.forward)} tgt {(target && target.gameObject.activeSelf ? Yp(target.position + Vector3.up * .6f - eyes.position) : "-")} goal {goal}");
    }

    static void Look(Vector3 from, Vector3 at) { camera.transform.position = from; camera.transform.LookAt(at); }

    static async void Check()
    {
        int exit = 1;
        try
        {
            Application.logMessageReceived += (msg, trace, kind) =>
            {
                if (kind == LogType.Exception) error = msg + "\n" + trace;
            };
            Time.captureFramerate = 30;
            UnityEngine.Random.InitState(1234);
            if (Directory.Exists("LiveFrames")) Directory.Delete("LiveFrames", true);
            Directory.CreateDirectory("LiveFrames");

            camera = new GameObject("Camera").AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.12f, .16f, .2f);
            camera.fieldOfView = 55;
            camera.targetTexture = new RenderTexture(W, H, 24);
            pixels = new Texture2D(W, H, TextureFormat.RGB24, false);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2.5f;
            sun.transform.rotation = Quaternion.Euler(40, 200, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.gray;

            HL2FXLibrary.Instance = new GameObject("HL2FX").AddComponent<HL2FXLibrary>();
            ShootLibrary.Instance = new GameObject("Shoot").AddComponent<ShootLibrary>();
            ExplosionLibrary.Instance = new GameObject("Explode").AddComponent<ExplosionLibrary>();
            GTHealth.Instance = new GameObject("Health").AddComponent<GTHealth>();

            Box(new Vector3(0, -.05f, 0), new Vector3(40, .1f, 40), new Color(.3f, .3f, .28f));

            var gorilla = new GameObject("Gorilla");
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(gorilla.transform, false);
            body.transform.localPosition = new Vector3(0, .6f, 0);
            body.transform.localScale = new Vector3(.5f, .6f, .5f);
            body.GetComponent<Renderer>().sharedMaterial = FxStand.Unlit(new Color(.45f, .3f, .2f));
            var rb = gorilla.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            GNPC.GlobalGorillaTransform = gorilla.transform;
            gorilla.transform.position = new Vector3(0, 0, -20);
            gorilla.SetActive(false);

            await FloorScene(gorilla);
            await CeilingScene(gorilla);
            await GroundScene(gorilla);
            await CameraScene(gorilla);

            var turretLogs = Log.Lines.Where(l => l.StartsWith("warn") || l.StartsWith("error") || l.StartsWith("exception")).ToList();
            Expect(turretLogs.Count == 0, "no warnings/errors from turret code" + (turretLogs.Count > 0 ? ": " + string.Join(" | ", turretLogs.Take(5)) : ""));
            Note("sounds played: " + string.Join(", ", GSounds.Played.GroupBy(s => s).Select(g => g.Key + "x" + g.Count())));
            Note("bullet hits: " + string.Join(", ", ShootLibrary.Hits.Select(kv => kv.Key + "x" + kv.Value)));
            Note("fx: " + string.Join(", ", FxStand.Counts.Select(kv => kv.Key + "x" + kv.Value)));
            Note("net effects: " + string.Join(", ", PhysNetworking.Effects.GroupBy(s => s).Select(g => g.Key + "x" + g.Count())));

            File.WriteAllText("live-frames.txt", frames.ToString());
            File.WriteAllText("live-trace.txt", trace.ToString());
            File.WriteAllText("live-report.txt", report.ToString());
            Debug.Log(failures.Count == 0 ? "Turret live fixture passed" : "Turret live fixture FAILED: " + string.Join("; ", failures));
            exit = failures.Count == 0 ? 0 : 2;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            File.WriteAllText("live-report.txt", report + "\nEXCEPTION " + e);
            File.WriteAllText("live-frames.txt", frames.ToString());
        }
        EditorApplication.ExitPlaymode();
        EditorApplication.Exit(exit);
    }

    static void Walk(GameObject g, Vector3 a, Vector3 b, float t)
    {
        g.transform.position = Vector3.Lerp(a, b, t);
    }

    static async Awaitable Walk(GameObject g, Vector3 a, Vector3 b, int count, Action each = null)
    {
        for (int i = 0; i < count; i++) await Step(1, () => { Walk(g, a, b, i / (float)(count - 1)); each?.Invoke(); });
    }

    static string Clean(string s) => string.IsNullOrEmpty(s) ? "?" : s;

    static async Awaitable FloorScene(GameObject gorilla)
    {
        Note("== floor turret ==");
        var origin = new Vector3(0, 0, 0);
        var turret = Spawn<FloorTurret>("FloorTurret_P", origin, Quaternion.identity);
        var wall = Box(new Vector3(2.5f, 1, 3), new Vector3(.2f, 2, 2), new Color(.5f, .5f, .55f));
        Look(new Vector3(3.5f, 2.2f, -3.5f), new Vector3(0, .6f, 2.5f));

        Vector3 startPos = turret.transform.position;
        await Step(45);
        Note("idle state: " + Clean(turret.GetCurrentState()));
        Expect(Vector3.Distance(turret.transform.position, startPos) < .05f, $"floor turret sits still on its own (moved {Vector3.Distance(turret.transform.position, startPos):F3} m)");
        Expect(Quaternion.Angle(turret.transform.rotation, Quaternion.identity) < 3f, $"floor turret stays upright on its own ({Quaternion.Angle(turret.transform.rotation, Quaternion.identity):F1} deg)");

        gorilla.transform.position = new Vector3(-4, 0, 4);
        gorilla.SetActive(true);
        int shots0 = ShootLibrary.Shots;
        float dmg0 = RetroPlayerTargets.PlayerDamage;
        var muzzle = Find(turret, "eyes");
        var aim = new AimTrack(muzzle, gorilla.transform, "floor tracking") { When = () => turret.GetCurrentState() == "ActiveThink" };
        var states = new HashSet<string>();
        float tilt = 0f;
        await Walk(gorilla, new Vector3(-4, 0, 4), new Vector3(-1.5f, 0, 4), 45, () => { states.Add(Clean(turret.GetCurrentState())); tilt = Mathf.Max(tilt, Vector3.Angle(turret.transform.up, Vector3.up)); });
        Expect(tilt < 5f && !states.Contains("TippedThink"), $"floor turret deploys without tipping itself over (max tilt {tilt:F1} deg)");
        await Walk(gorilla, new Vector3(-1.5f, 0, 4), new Vector3(1.5f, 0, 4), 90, () => { aim.Sample(); Trace(turret, gorilla.transform); states.Add(Clean(turret.GetCurrentState())); });
        Note("states seen: " + string.Join(" > ", states));
        var r = aim.Report();
        Expect(ShootLibrary.Shots > shots0 + 10, $"floor turret fires at the gorilla ({ShootLibrary.Shots - shots0} shots)");
        Expect(RetroPlayerTargets.PlayerDamage > dmg0, $"floor turret hurts the gorilla ({RetroPlayerTargets.PlayerDamage - dmg0:F0} dmg)");
        Expect(r.meanOff < 12f, $"floor turret keeps the gun on the gorilla (mean {r.meanOff:F1} deg off)");
        Expect(r.jumpy < .15f && r.maxTurn < 12f, $"floor turret aims smoothly (max {r.maxTurn:F1} deg/frame, {r.jumpy:P0} stepping)");
        Expect(Vector3.Distance(turret.transform.position, startPos) < .05f, $"floor turret doesn't skate around while firing (moved {Vector3.Distance(turret.transform.position, startPos):F3} m)");

        int hidden = ShootLibrary.Shots;
        await Walk(gorilla, new Vector3(1.5f, 0, 4), new Vector3(3.2f, 0, 3), 30);
        await Step(60);
        Expect(ShootLibrary.Shots - hidden < 25, $"floor turret stops shooting once the gorilla hides ({ShootLibrary.Shots - hidden} shots after)");
        gorilla.SetActive(false);
        await Step(30);
        Note("after hiding: " + Clean(turret.GetCurrentState()));

        var trb = turret.GetComponent<Rigidbody>();
        if (trb)
        {
            trb.AddForceAtPosition(new Vector3(0, 0, 6f), turret.transform.position + Vector3.up * 1f, ForceMode.Impulse);
            await Step(150, () => states.Add(Clean(turret.GetCurrentState())));
            Note("after knock: " + Clean(turret.GetCurrentState()) + " tilt " + Vector3.Angle(turret.transform.up, Vector3.up).ToString("F0"));
            Expect(turret.IsDead || !turret || Vector3.Angle(turret.transform.up, Vector3.up) > 40f || states.Any(s => s.Contains("Tip")),
                "floor turret reacts to being knocked over (tipped / self destruct)");
            await Step(240);
            Expect(!turret || turret.IsDead, "a tipped floor turret self-destructs");
        }
        if (turret) Object.Destroy(turret.gameObject);
        Object.Destroy(wall);
        await Step(10);
    }

    static async Awaitable CeilingScene(GameObject gorilla)
    {
        Note("== ceiling turret ==");
        var ceiling = Box(new Vector3(0, 3.1f, 0), new Vector3(8, .2f, 8), new Color(.35f, .35f, .38f));
        var turret = Spawn<CeilingTurret>("CeilingTurret_P", new Vector3(0, 3f, 0), Quaternion.identity);
        Look(new Vector3(4.5f, 1.4f, -4.5f), new Vector3(0, 1.6f, 1));
        await Step(45);
        Note("idle state: " + Clean(turret.GetCurrentState()));

        gorilla.transform.position = new Vector3(-4, 0, 3);
        gorilla.SetActive(true);
        int shots0 = ShootLibrary.Shots;
        var aim = new AimTrack(Find(turret, "eyes"), gorilla.transform, "ceiling tracking") { When = () => turret.GetCurrentState() == "ActiveThink" };
        var states = new HashSet<string>();
        await Walk(gorilla, new Vector3(-4, 0, 3), new Vector3(-1, 0, 3), 60, () => states.Add(Clean(turret.GetCurrentState())));
        await Walk(gorilla, new Vector3(-1, 0, 3), new Vector3(2.5f, 0, 1), 90, () => { aim.Sample(); Trace(turret, gorilla.transform); states.Add(Clean(turret.GetCurrentState())); });
        await Walk(gorilla, new Vector3(2.5f, 0, 1), new Vector3(1, 0, -2.5f), 60, () => { aim.Sample(); states.Add(Clean(turret.GetCurrentState())); });
        Note("states seen: " + string.Join(" > ", states));
        var r = aim.Report();
        Expect(ShootLibrary.Shots > shots0 + 10, $"ceiling turret fires ({ShootLibrary.Shots - shots0} shots)");
        Expect(r.meanOff < 15f, $"ceiling turret keeps the gun on the gorilla (mean {r.meanOff:F1} deg off)");
        Expect(r.jumpy < .15f && r.maxTurn < 12f, $"ceiling turret aims smoothly (max {r.maxTurn:F1} deg/frame, {r.jumpy:P0} stepping)");

        gorilla.SetActive(false);
        await Step(60);
        for (int i = 0; i < 40 && !turret.IsDead; i++) turret.TakeDamage(60f, GTHealth.DamageType.Bullet, turret.transform.position, Vector3.down);
        await Step(90);
        Expect(turret.IsDead, "ceiling turret dies when shot enough");
        Object.Destroy(turret.gameObject);
        Object.Destroy(ceiling);
        await Step(10);
    }

    static async Awaitable GroundScene(GameObject gorilla)
    {
        Note("== ground turret ==");
        var turret = Spawn<GroundTurret>("GroundTurret_P", new Vector3(0, 26f * HL2Props.HU, 0), Quaternion.identity);
        Look(new Vector3(3.5f, 2f, -2.5f), new Vector3(0, .3f, 2.5f));
        await Step(60);
        Note("idle state: " + Clean(turret.GetCurrentState()));
        Expect(turret.GetComponentsInChildren<LineRenderer>(true).Any(l => l.enabled), "ground turret sweeps its scan lasers while idle");

        gorilla.transform.position = new Vector3(-4, 0, 5);
        gorilla.SetActive(true);
        int shots0 = ShootLibrary.Shots;
        await Walk(gorilla, new Vector3(-4, 0, 5), new Vector3(0, 0, 4), 60);
        await Walk(gorilla, new Vector3(0, 0, 4), new Vector3(4, 0, 5), 60);
        Expect(ShootLibrary.Shots > shots0 + 10, $"ground turret fires into its cone ({ShootLibrary.Shots - shots0} shots)");
        gorilla.SetActive(false);
        turret.TakeDamage(500f, GTHealth.DamageType.Bullet);
        await Step(2);
        Expect(!turret.IsDead, "ground turret shrugs off bullets");
        turret.TakeDamage(500f, GTHealth.DamageType.Blast);
        await Step(120);
        Expect(turret.IsDead, "ground turret dies to a blast");
        Object.Destroy(turret.gameObject);
        await Step(10);
    }

    static async Awaitable CameraScene(GameObject gorilla)
    {
        Note("== combine camera ==");
        var ceiling = Box(new Vector3(0, 3.1f, 0), new Vector3(8, .2f, 8), new Color(.35f, .35f, .38f));
        var cam = Spawn<CombineCamera>("CombineCamera_P", new Vector3(0, 3f, 0), Quaternion.identity);
        Look(new Vector3(3.5f, 1.6f, -3.5f), new Vector3(0, 2f, 1));
        await Step(60);
        Note("idle state: " + Clean(cam.GetCurrentState()));

        gorilla.transform.position = new Vector3(-3, 0, 4);
        gorilla.SetActive(true);
        var aim = new AimTrack(Find(cam, "eyes"), gorilla.transform, "camera tracking") { When = () => cam.GetCurrentState().StartsWith("ActiveThink") };
        var states = new HashSet<string>();
        int klaxon0 = GSounds.Played.Count(s => s == "klaxon1");
        await Walk(gorilla, new Vector3(-3, 0, 4), new Vector3(0, 0, 3), 60, () => states.Add(Clean(cam.GetCurrentState())));
        await Walk(gorilla, new Vector3(0, 0, 3), new Vector3(3, 0, 2), 90, () => { aim.Sample(); states.Add(Clean(cam.GetCurrentState())); });
        Note("states seen: " + string.Join(" > ", states));
        var r = aim.Report();
        Expect(GSounds.Played.Count(s => s == "klaxon1") > klaxon0, "camera gets angry at the gorilla (klaxon)");
        Expect(GSounds.Played.Count(s => s == "turr_click1") >= 2, "camera takes pictures");
        Expect(r.meanOff < 15f, $"camera keeps looking at the gorilla (mean {r.meanOff:F1} deg off)");
        Expect(r.jumpy < .15f && r.maxTurn < 12f, $"camera turns smoothly (max {r.maxTurn:F1} deg/frame, {r.jumpy:P0} stepping)");

        gorilla.SetActive(false);
        await Step(30);
        cam.TakeDamage(500f, GTHealth.DamageType.Bullet);
        await Step(90);
        Expect(cam.IsDead || cam.GetCurrentState() == "" || cam.GetCurrentState().Contains("Death"), "camera dies when shot");
        Object.Destroy(cam.gameObject);
        Object.Destroy(ceiling);
        await Step(10);
    }
}
