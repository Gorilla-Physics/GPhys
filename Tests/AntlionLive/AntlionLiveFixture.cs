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

// Editor-only: runs the real Antlion.cs AI in play mode on a baked navmesh against a capsule "gorilla" and a dummy
// enemy, records a video of every scene and checks what HL2's npc_antlion would do in each one.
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
using UnityEngine.AI;
using Object = UnityEngine.Object;

public static class AntlionLiveFixture
{
    const string Key = "AntlionLiveFixture.Run";
    const int W = 640, H = 400;
    const float HU = HL2Props.HU;
    static Camera camera;
    static Texture2D pixels;
    static int frames;
    static string error;
    static readonly StringBuilder report = new(), trace = new();
    static readonly List<string> failures = new();
    static readonly List<GameObject> scenery = new();
    static GameObject gorilla;
    static Transform follow;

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
        Debug.Log("[antlion live] " + line);
        if (!ok) failures.Add(what);
    }

    static void Note(string what) { report.AppendLine("     " + what); Debug.Log("[antlion live] " + what); }

    static readonly List<Antlion> watched = new();
    static readonly Dictionary<Antlion, HashSet<string>> seen = new();

    static void Watch(Antlion a) { watched.Add(a); seen[a] = new HashSet<string>(); }
    static bool Saw(Antlion a, string part) => seen.TryGetValue(a, out var s) && s.Any(x => x.Contains(part));
    static string Seen(Antlion a) => string.Join(" > ", seen[a].Select(s => s.Split('/')[1].Trim()).Distinct());

    static async Awaitable Step(int count = 1, Action each = null)
    {
        for (int i = 0; i < count; i++)
        {
            await Awaitable.NextFrameAsync();
            if (error != null) throw new Exception(error);
            each?.Invoke();
            foreach (var a in watched)
            {
                if (!a) continue;
                string st = a.GetCurrentState();
                seen[a].Add(st);
                trace.AppendLine($"{frames,5} {a.name,-10} {st,-60} pos {a.transform.position.x,6:F2} {a.transform.position.y,6:F2} {a.transform.position.z,6:F2} hp {a.CurrentHealth,5:F1}");
            }
            if (follow)
            {
                Vector3 at = follow.position + Vector3.up * .5f;
                Vector3 want = at + new Vector3(4.5f, 3f, -4.5f);
                camera.transform.position = Vector3.Lerp(camera.transform.position, want, .08f);
                camera.transform.rotation = Quaternion.Slerp(camera.transform.rotation, Quaternion.LookRotation(at - camera.transform.position), .15f);
            }
            camera.Render();
            RenderTexture.active = camera.targetTexture;
            pixels.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes("LiveFrames/f" + frames++.ToString("D5") + ".png", pixels.EncodeToPNG());
        }
    }

    static async Awaitable Seconds(float s, Action each = null) => await Step(Mathf.RoundToInt(s * 30), each);

    static GameObject Box(Vector3 pos, Vector3 size, Color c)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.position = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = FxStand.Unlit(c);
        scenery.Add(g);
        return g;
    }

    static NavMeshDataInstance navInstance;
    static void BakeNavMesh()
    {
        if (navInstance.valid) navInstance.Remove();
        var sources = new List<NavMeshBuildSource>();
        foreach (var g in scenery)
        {
            if (!g) continue;
            var mf = g.GetComponent<MeshFilter>();
            sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = mf.sharedMesh, transform = g.transform.localToWorldMatrix, area = 0 });
        }
        var settings = NavMesh.GetSettingsByID(0);
        var data = NavMeshBuilder.BuildNavMeshData(settings, sources, new Bounds(Vector3.zero, new Vector3(200, 40, 200)), Vector3.zero, Quaternion.identity);
        navInstance = NavMesh.AddNavMeshData(data);
    }

    static Antlion Spawn(string name, Vector3 pos, float yaw, bool worker = false, bool burrowed = false)
    {
        var a = (Antlion)(worker ? Plugin.Instance.SpawnAntlionWorker(pos, Quaternion.Euler(0, yaw, 0), burrowed)
                                 : Plugin.Instance.SpawnAntlion(pos, Quaternion.Euler(0, yaw, 0), burrowed));
        a.name = name;
        Watch(a);
        return a;
    }

    static CombineSoldier Dummy(Vector3 pos)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        g.name = "Combine dummy";
        g.transform.position = pos + Vector3.up;
        g.GetComponent<Renderer>().sharedMaterial = FxStand.Unlit(new Color(.25f, .35f, .55f));
        var root = new GameObject("CombineSoldier");
        root.transform.position = pos;
        g.transform.SetParent(root.transform, true);
        return root.AddComponent<CombineSoldier>();
    }

    static void PlaceGorilla(Vector3? feet)
    {
        if (feet == null) { gorilla.SetActive(false); GNPC.GlobalGorillaTransform = null; return; }
        gorilla.SetActive(true);
        gorilla.transform.position = feet.Value + Vector3.up;
        GNPC.GlobalGorillaTransform = gorilla.transform;
    }

    static void Clear()
    {
        foreach (var a in watched) { if (a && a.LastRagdoll) Object.Destroy(a.LastRagdoll); if (a) Object.Destroy(a.gameObject); }
        foreach (var o in Plugin.Instance.createdObjects) if (o) Object.Destroy(o);
        foreach (var t in TempEntity.ActiveTempEntities.ToArray()) if (t) Object.Destroy(t.gameObject);
        TempEntity.ActiveTempEntities.Clear();
        watched.Clear();
        Plugin.Instance.createdObjects.Clear();
    }

    static float Health => GTHealth.Instance.currentHealth;
    static float Taken(GTHealth.DamageType t) => GTHealth.Instance.Taken.TryGetValue(t, out var v) ? v : 0;

    static async void Check()
    {
        int exit = 1;
        try
        {
            Application.logMessageReceived += (msg, st, kind) => { if (kind == LogType.Exception) error = msg + "\n" + st; };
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

            var plugin = new GameObject("Plugin").AddComponent<Plugin>();
            Plugin.Instance = plugin;
            plugin.AntlionPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/Antlion_P.prefab");
            plugin.AntlionWorkerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/AntlionWorker_P.prefab");
            plugin.AntlionCounterpart = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/Ragdolls/AntlionRagdoll_P.prefab");
            Expect(plugin.AntlionPrefab && plugin.AntlionWorkerPrefab, "antlion prefabs load");
            HL2FXLibrary.Instance = new GameObject("HL2FX").AddComponent<HL2FXLibrary>();
            GTWaterSplashManager.Instance = new GameObject("Splash").AddComponent<GTWaterSplashManager>();
            GTHealth.Instance = new GameObject("Health").AddComponent<GTHealth>();
            GTHealth.Instance.currentHealth = 100000;

            Box(new Vector3(0, -.05f, 0), new Vector3(70, .1f, 70), new Color(.33f, .3f, .26f));
            BakeNavMesh();

            gorilla = new GameObject("Gorilla");
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(gorilla.transform, false);
            body.transform.localPosition = new Vector3(0, -.4f, 0);
            body.transform.localScale = new Vector3(.5f, .6f, .5f);
            body.GetComponent<Renderer>().sharedMaterial = FxStand.Unlit(new Color(.45f, .3f, .2f));
            gorilla.AddComponent<Rigidbody>().isKinematic = true;
            PlaceGorilla(null);

            await SoldierScene();
            await JumpScene();
            await FlipScene();
            await WorkerScene();
            await BurrowScene();
            await ThumperScene();
            await BugbaitScene();
            await DrownScene();

            var logs = Log.Lines.ToArray().Where(l => l.StartsWith("warn") || l.StartsWith("error") || l.StartsWith("exception")).ToList();
            Expect(logs.Count == 0, "no warnings/errors from antlion code" + (logs.Count > 0 ? ": " + string.Join(" | ", logs.Distinct().Take(6)) : ""));
            Note("sounds: " + string.Join(", ", GSounds.Played.ToArray().GroupBy(s => s).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count())));
            var missing = GSounds.Played.ToArray().Distinct().Where(s => !GSounds.Get(s)).ToList();
            Note("missing clips: " + (missing.Count == 0 ? "none" : string.Join(", ", missing)));
            Note("fx: " + string.Join(", ", FxStand.Counts.Select(kv => kv.Key + "x" + kv.Value)));
            Note("net effects: " + string.Join(", ", PhysNetworking.Effects.GroupBy(s => s).Select(g => g.Key + "x" + g.Count())));

            File.WriteAllText("live-frames.txt", frames.ToString());
            File.WriteAllText("live-trace.txt", trace.ToString());
            File.WriteAllText("live-report.txt", report.ToString());
            Debug.Log(failures.Count == 0 ? "Antlion live fixture passed" : "Antlion live fixture FAILED: " + string.Join("; ", failures));
            exit = failures.Count == 0 ? 0 : 2;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            File.WriteAllText("live-report.txt", report + "\nEXCEPTION " + e);
            File.WriteAllText("live-trace.txt", trace.ToString());
            File.WriteAllText("live-frames.txt", frames.ToString());
        }
        EditorApplication.ExitPlaymode();
        EditorApplication.Exit(exit);
    }

    static async Awaitable SoldierScene()
    {
        Note("== soldier chases and claws the gorilla ==");
        var a = Spawn("soldier", Vector3.zero, 0);
        follow = a.transform;
        camera.transform.position = new Vector3(4.5f, 3, -4.5f);
        await Seconds(1);
        Expect(a.GetCurrentState().Contains("IDLE"), "antlion idles with nobody about: " + a.GetCurrentState());

        PlaceGorilla(new Vector3(0, 0, 7));
        float slash0 = Taken(GTHealth.DamageType.Slash);
        int launches0 = GTHealth.Instance.Launches.Count;
        float maxSpeed = 0;
        Vector3 last = a.transform.position;
        await Seconds(8, () =>
        {
            maxSpeed = Mathf.Max(maxSpeed, (a.transform.position - last).magnitude * 30f);
            last = a.transform.position;
            gorilla.transform.position += new Vector3(Mathf.Sin(Time.time * 1.3f), 0, 0) * .02f;
        });
        Note("states: " + Seen(a));
        Note($"top speed {maxSpeed / HU:F0} HU/s");
        Expect(Saw(a, "COMBAT"), "antlion goes into combat when it sees the gorilla");
        Expect(Saw(a, "CHASE_ENEMY"), "antlion chases the gorilla");
        Expect(Saw(a, "MELEE_ATTACK1") || Saw(a, "POUNCE"), "antlion swipes or pounces");
        Expect(Taken(GTHealth.DamageType.Slash) > slash0, $"claws hurt the gorilla ({Taken(GTHealth.DamageType.Slash) - slash0:F0} slash)");
        Expect(GTHealth.Instance.Launches.Count > launches0, "claw hits shove the gorilla");
        Expect(maxSpeed / HU < 450, $"runs at about HL2 speed ({maxSpeed / HU:F0} HU/s, run_all is 355)");
        var head = a.transform.position - gorilla.transform.position; head.y = 0;
        Expect(Vector3.Angle(a.transform.forward, -head) < 35, $"antlion faces the gorilla while fighting ({Vector3.Angle(a.transform.forward, -head):F0} deg off)");

        a.TakeDamage(40, GTHealth.DamageType.Bullet, a.WorldSpaceCenter(), Vector3.back);
        await Seconds(1.5f);
        Expect(a.IsDead, "antlion dies to bullets");
        var rag = a.LastRagdoll;
        Expect(rag, "a shot antlion leaves a ragdoll");
        if (rag) Object.Destroy(rag, 1);
        PlaceGorilla(null);
        Clear();
        await Step(5);
    }

    static async Awaitable JumpScene()
    {
        Note("== soldier leaps at a far enemy ==");
        var a = Spawn("jumper", new Vector3(0, 0, -12), 0);
        follow = a.transform;
        PlaceGorilla(new Vector3(0, 0, 12));
        float maxAir = 0;
        await Seconds(9, () => maxAir = Mathf.Max(maxAir, a.transform.position.y));
        Note("states: " + Seen(a));
        Expect(Saw(a, "ANTLION_JUMP"), "antlion uses its jump schedule on a target 24 m away");
        Expect(maxAir > 64 * HU, $"the jump leaves the ground ({maxAir / HU:F0} HU apex)");
        Expect(Saw(a, "GLIDE") && Saw(a, "LAND"), "glides then lands");
        Expect(!a.IsDead && a.transform.position.y < .3f && a.transform.position.y > -.3f, $"lands back on the floor (y {a.transform.position.y:F2})");
        PlaceGorilla(null);
        Clear();
        await Step(5);
    }

    static async Awaitable FlipScene()
    {
        Note("== a blast flips antlions over ==");
        var a = Spawn("flipped", Vector3.zero, 90);
        var b = Spawn("neighbour", new Vector3(1.4f, 0, 0), 90);
        follow = a.transform;
        await Seconds(1);
        a.TakeDamage(26, GTHealth.DamageType.Blast, a.WorldSpaceCenter() + Vector3.left * .5f, Vector3.left);
        await Seconds(.4f);
        Expect(!a.IsDead, "26 blast damage doesn't kill a 30 hp antlion");
        Expect(Saw(a, "FLIP"), "the blast flips it");
        Expect(Saw(b, "FLIP"), "the shove cascades into its neighbour");
        a.TakeDamage(2, GTHealth.DamageType.Bullet, a.WorldSpaceCenter(), Vector3.up);
        await Step(2);
        Expect(a.IsDead, "a flipped antlion takes 4x damage (2 bullet dmg kills it at 4 hp)");
        await Seconds(4);
        Note("neighbour: " + Seen(b));
        Expect(!b.IsDead && (b.GetCurrentState().Contains("IDLE") || b.GetCurrentState().Contains("ALERT") || b.GetCurrentState().Contains("COMBAT")), "the neighbour gets back up: " + b.GetCurrentState());
        b.TakeDamage(60, GTHealth.DamageType.Blast, b.WorldSpaceCenter(), Vector3.up);
        await Seconds(1);
        Expect(b.IsDead && !b.LastRagdoll, "a lethal blast gibs instead of ragdolling");
        Clear();
        await Step(5);
    }

    static async Awaitable WorkerScene()
    {
        Note("== worker spits acid, then bursts ==");
        var w = Spawn("worker", Vector3.zero, 0, worker: true);
        follow = w.transform;
        PlaceGorilla(new Vector3(0, 0, 12));
        float acid0 = Taken(GTHealth.DamageType.Acid);
        int spits = 0;
        var lastPos = new Dictionary<TempEntity, Vector3>();
        var landed = new List<Vector3>();
        await Seconds(9, () =>
        {
            spits = Mathf.Max(spits, TempEntity.ActiveTempEntities.Count);
            foreach (var kv in lastPos.ToArray()) if (!kv.Key || !TempEntity.ActiveTempEntities.Contains(kv.Key)) { landed.Add(kv.Value); lastPos.Remove(kv.Key); }
            foreach (var s in TempEntity.ActiveTempEntities) if (s) lastPos[s] = s.transform.position;
        });
        Note("loogies ended at: " + string.Join(" ", landed.Take(12).Select(p => $"({p.x:F1},{p.y:F1},{p.z:F1})")) + $" gorilla head {gorilla.transform.position}");
        Note("states: " + Seen(w));
        Expect(Saw(w, "WORKER_RANGE_ATTACK1"), "worker picks its spit attack at 12 m");
        Expect(GSounds.Played.Contains("antlion_shoot3") || GSounds.Played.Contains("antlion_shoot2"), "spit plays PoisonShoot");
        Expect(spits >= 6, $"each spit throws six loogies ({spits} alive at once)");
        Expect(Taken(GTHealth.DamageType.Acid) > acid0, $"spit lands on the gorilla ({Taken(GTHealth.DamageType.Acid) - acid0:F1} acid)");

        PlaceGorilla(new Vector3(0, 0, 2.2f));
        var dummy = Dummy(new Vector3(1.6f, 0, 0));
        await Seconds(1);
        float poison0 = Taken(GTHealth.DamageType.Poison);
        w.TakeDamage(500, GTHealth.DamageType.Bullet, w.WorldSpaceCenter(), Vector3.back);
        await Seconds(3);
        Note("after death: " + Seen(w));
        Expect(Saw(w, "WORKER_EXPLODE"), "a dying worker plays its burst animation");
        Expect(!w, "the worker is gone after bursting");
        Expect(dummy.CurrentHealth < 50, $"the burst poisons a nearby npc ({50 - dummy.CurrentHealth:F0} dmg)");
        Expect(Taken(GTHealth.DamageType.Poison) > poison0, "the burst poisons the gorilla standing next to it");
        Expect(GSounds.Played.Any(s => s.StartsWith("antlion_burst")), "burst sound plays");
        Object.Destroy(dummy.gameObject);
        PlaceGorilla(null);
        Clear();
        await Step(5);
    }

    static async Awaitable BurrowScene()
    {
        Note("== burrowed antlion digs out ==");
        PlaceGorilla(new Vector3(0, 0, 6));
        var a = Spawn("burrowed", Vector3.zero, 0, burrowed: true);
        follow = a.transform;
        await Step(2);
        Expect(a.GetComponentsInChildren<SkinnedMeshRenderer>().All(r => !r.enabled), "starts hidden underground");
        int dust0 = FxStand.Counts.TryGetValue("dust", out var d) ? d : 0;
        await Seconds(6);
        Note("states: " + Seen(a));
        Expect(Saw(a, "BURROW_OUT"), "digs out");
        Expect(a.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r => r.enabled), "visible once out");
        Expect((FxStand.Counts.TryGetValue("dust", out d) ? d : 0) > dust0, "kicks up dust");
        Expect(GSounds.Played.Contains("antlion_digup1"), "plays BurrowOut");
        Expect(Saw(a, "COMBAT"), "goes for the gorilla after digging out");
        PlaceGorilla(null);
        Clear();
        await Step(5);
    }

    static async Awaitable ThumperScene()
    {
        Note("== antlion runs from a thumper ==");
        var a = Spawn("thumped", Vector3.zero, 0);
        follow = a.transform;
        var thumper = Box(new Vector3(0, .5f, -1.5f), new Vector3(.4f, 1f, .4f), new Color(.8f, .6f, .1f));
        await Seconds(1);
        float t = 0;
        await Seconds(7, () => { if ((t += Time.deltaTime) > 1) { t = 0; a.FleeFromThumper(thumper.transform.position); } });
        float dist = Vector3.Distance(a.transform.position, thumper.transform.position);
        Note("states: " + Seen(a) + $", ends {dist:F1} m from the thumper");
        Expect(Saw(a, "FLEE_THUMPER"), "runs from the thumper");
        Expect(dist > 10, $"gets well away ({dist / HU:F0} HU, thumper radius 1000)");
        Expect(GSounds.Played.Contains("antlion_charge_loop1"), "the agitated run loop plays");
        Object.Destroy(thumper);
        scenery.Remove(thumper);
        Clear();
        await Step(5);
    }

    static async Awaitable BugbaitScene()
    {
        Note("== bugbait turns antlions on the combine ==");
        var a = Spawn("baited", new Vector3(-10, 0, -6), 0);
        follow = a.transform;
        PlaceGorilla(new Vector3(-8, 0, -6));
        await Seconds(.5f);
        var dummy = Dummy(new Vector3(4, 0, 6));
        float slash0 = Taken(GTHealth.DamageType.Slash);
        var heard = Antlion.BugbaitHit(new Vector3(3, 0, 5));
        Expect(heard.Contains(a), "the antlion hears bugbait");
        await Seconds(9);
        Note("states: " + Seen(a));
        Expect(Saw(a, "CHASE_BUGBAIT") || Saw(a, "CHASE_ENEMY"), "runs to the bugbait (or straight at the enemy it picked there; CHASE_BUGBAIT breaks on SEE_ENEMY)");
        Expect(dummy.CurrentHealth < 50, $"attacks the combine near the bait ({50 - dummy.CurrentHealth:F0} dmg)");
        Expect(Taken(GTHealth.DamageType.Slash) == slash0, "leaves the gorilla alone once baited");
        Object.Destroy(dummy.gameObject);
        PlaceGorilla(null);
        Clear();
        await Step(5);
    }

    static async Awaitable DrownScene()
    {
        Note("== antlion drowns ==");
        var water = new GameObject("Water").AddComponent<GPhysWaterVolume>();
        water.bounds = new Bounds(new Vector3(0, .5f, 20), new Vector3(6, 3, 6));
        var vis = Box(new Vector3(0, .5f, 20), new Vector3(6, 3, 6), new Color(.2f, .4f, .8f, .4f));
        Object.Destroy(vis.GetComponent<Collider>());
        scenery.Remove(vis);
        var a = Spawn("drowner", new Vector3(0, 0, 20), 0);
        follow = a.transform;
        await Seconds(6);
        Note("states: " + Seen(a));
        Expect(Saw(a, "ANTLION_DROWN"), "drowns in deep water");
        Expect(a.IsDead, "dies about 4 s later");
        Expect(FxStand.Counts.ContainsKey("splash"), "splashes while drowning");
        Object.Destroy(water.gameObject);
        Object.Destroy(vis);
        Clear();
        await Step(5);
    }
}
