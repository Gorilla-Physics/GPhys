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

// Editor-only: runs the real RollerMine.cs AI in play mode (real rigidbody physics) against a capsule "gorilla",
// records a video of every scene and checks what HL2's npc_rollermine would do in each one.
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

public static class RollerMineLiveFixture
{
    const string Key = "RollerMineLiveFixture.Run";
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
        Debug.Log("[rollermine live] " + line);
        if (!ok) failures.Add(what);
    }

    static void Note(string what) { report.AppendLine("     " + what); Debug.Log("[rollermine live] " + what); }

    static readonly List<GNPC> watched = new();
    static readonly Dictionary<GNPC, HashSet<string>> seen = new();

    static void Watch(GNPC a) { watched.Add(a); seen[a] = new HashSet<string>(); }
    static bool Saw(GNPC a, string part) => seen.TryGetValue(a, out var s) && s.Any(x => x.Contains(part));
    static string Seen(GNPC a) => string.Join(" > ", seen[a]);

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
                trace.AppendLine($"{frames,5} {a.name,-10} {st,-60} pos {a.transform.position.x,6:F2} {a.transform.position.y,6:F2} {a.transform.position.z,6:F2} hp {a.CurrentHealth,5:F1} v {(a.GetComponent<Rigidbody>() ? a.GetComponent<Rigidbody>().linearVelocity.magnitude : 0),5:F2}");
            }
            if (follow)
            {
                Vector3 at = follow.position + Vector3.up * .5f;
                Vector3 want = at + new Vector3(3.5f, 2.2f, -3.5f);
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

    static RollerMine Spawn(string name, Vector3 pos, bool buried = false)
    {
        var r = (RollerMine)Plugin.Instance.SpawnRollerMine(pos, Quaternion.identity, buried);
        r.name = name;
        Watch(r);
        return r;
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
            plugin.RollerMinePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/RollerMine_P.prefab");
            Expect(plugin.RollerMinePrefab, "rollermine prefab loads");
            ExplosionLibrary.Instance = new GameObject("Explode").AddComponent<ExplosionLibrary>();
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

            await ChaseScene();
            await PursuitScene();
            await SoldierScene();
            await BlastScene();
            await BuriedScene();
            await WaterScene();

            var logs = Log.Lines.ToArray().Where(l => l.StartsWith("warn") || l.StartsWith("error") || l.StartsWith("exception")).ToList();
            Expect(logs.Count == 0, "no warnings/errors from rollermine code" + (logs.Count > 0 ? ": " + string.Join(" | ", logs.Distinct().Take(6)) : ""));
            Note("sounds: " + string.Join(", ", GSounds.Played.ToArray().GroupBy(s => s).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count())));
            var missing = GSounds.Played.ToArray().Distinct().Where(s => !GSounds.Get(s)).ToList();
            Note("missing clips: " + (missing.Count == 0 ? "none" : string.Join(", ", missing)));
            Note("fx: " + string.Join(", ", FxStand.Counts.Select(kv => kv.Key + "x" + kv.Value)));
            Note("net effects: " + string.Join(", ", PhysNetworking.Effects.GroupBy(s => s).Select(g => g.Key + "x" + g.Count())));

            File.WriteAllText("live-frames.txt", frames.ToString());
            File.WriteAllText("live-trace.txt", trace.ToString());
            File.WriteAllText("live-report.txt", report.ToString());
            Debug.Log(failures.Count == 0 ? "RollerMine live fixture passed" : "RollerMine live fixture FAILED: " + string.Join("; ", failures));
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

    static float Ground(RollerMine r) => r.transform.position.y;

    static async Awaitable ChaseScene()
    {
        Note("== rollermine rolls at the gorilla and shocks it ==");
        var r = Spawn("roller", new Vector3(0, .5f, 0));
        follow = r.transform;
        camera.transform.position = new Vector3(3.5f, 2.2f, -3.5f);
        await Step(2);
        foreach (var c in r.GetComponentsInChildren<Collider>(true))
            Note($"collider {c.GetType().Name} on {c.name} active {c.gameObject.activeInHierarchy} enabled {c.enabled} trigger {c.isTrigger} bounds {c.bounds.size} " +
                 (c is MeshCollider mc ? $"convex {mc.convex} mesh {(mc.sharedMesh ? mc.sharedMesh.name + " v" + mc.sharedMesh.vertexCount : "NONE")}" : ""));
        await Seconds(1.5f);
        Expect(r.GetCurrentState().Contains("IDLE"), "sits idle with nobody about: " + r.GetCurrentState());
        Expect(Ground(r) < .4f && Ground(r) > -.1f, $"settles on the floor without flying off or falling through (y {Ground(r):F2})");

        PlaceGorilla(new Vector3(0, 0, 8));
        await Seconds(1.5f);
        Expect(!Saw(r, "COMBAT"), "an idle mine ignores a gorilla 8 m off (idle sight is vehicles-only past 300 HU)");
        PlaceGorilla(new Vector3(0, 0, 4.5f));
        float shock0 = Taken(GTHealth.DamageType.Shock);
        float maxY = 0, maxV = 0, airTime = 0;
        int shocks = 0;
        float lastShock = shock0, farthest = 0;
        await Seconds(15, () =>
        {
            var b = r.rb;
            maxV = Mathf.Max(maxV, b.linearVelocity.magnitude);
            maxY = Mathf.Max(maxY, Ground(r));
            if (Ground(r) > .6f) airTime += Time.deltaTime;
            if (Taken(GTHealth.DamageType.Shock) > lastShock) { shocks++; lastShock = Taken(GTHealth.DamageType.Shock); }
            if (shocks > 0) farthest = Mathf.Max(farthest, Vector3.Distance(r.transform.position, gorilla.transform.position));
        });
        Note("states: " + Seen(r));
        Note($"top speed {maxV / HU:F0} HU/s, highest {maxY:F2} m, {airTime:F1} s spent over 0.6 m, {shocks} shocks");
        Expect(Saw(r, "COMBAT"), "goes into combat");
        Expect(GSounds.Played.Any(s => s.StartsWith("rm_rmine")), "plays its sounds");
        Expect(shocks > 0, $"shocks the gorilla ({Taken(GTHealth.DamageType.Shock) - shock0:F0} shock dmg)");
        Expect(GTHealth.Instance.Launches.Count > 0, "a shock knocks the gorilla back");
        Expect(maxY < 1.2f, $"shock bounce is a short hop (peak {maxY:F2} m)");
        Note($"after its first shock it got as far as {farthest:F1} m from the gorilla");
        Expect(farthest < 5f, $"a shock bounce doesn't fling it across the map ({farthest:F1} m)");
        Expect(shocks >= 2, $"comes back for more after the stun ({shocks} shocks in 15 s)");
        Expect(airTime < 4f, $"doesn't spend its life in the air ({airTime:F1} s above 0.6 m in 15 s)");
        PlaceGorilla(null);
        Clear();
        await Step(5);
    }

    static async Awaitable PursuitScene()
    {
        Note("== rollermine chases a moving gorilla ==");
        var r = Spawn("chaser", new Vector3(-6, .5f, 0));
        follow = r.transform;
        PlaceGorilla(new Vector3(-6, 0, 4.5f));
        float closest = 99;
        await Seconds(15, () =>
        {
            gorilla.transform.position = new Vector3(-6 + Mathf.Sin(Time.time * .4f) * 7, 1, 4.5f + Time.time % 1 * 0);
            closest = Mathf.Min(closest, Vector3.Distance(r.transform.position, gorilla.transform.position - Vector3.up * .5f));
        });
        Note("states: " + Seen(r) + $", got within {closest:F2} m");
        Expect(closest < 1.2f, $"catches a strafing gorilla (closest {closest:F2} m)");
        Expect(Ground(r) > -.3f, "never falls through the floor");
        PlaceGorilla(null);
        Clear();
        await Step(5);
    }

    static async Awaitable SoldierScene()
    {
        Note("== rollermine leaves combine alone ==");
        var r = Spawn("friendly", new Vector3(0, .5f, 0));
        follow = r.transform;
        var dummy = Dummy(new Vector3(0, 0, 3));
        await Seconds(5);
        Note("states: " + Seen(r));
        Expect(dummy.CurrentHealth >= 50, "doesn't shock a combine soldier");
        Object.Destroy(dummy.gameObject);
        Clear();
        await Step(5);
    }

    static async Awaitable BlastScene()
    {
        Note("== a blast makes it pop ==");
        var r = Spawn("blasted", new Vector3(0, .5f, 0));
        follow = r.transform;
        await Seconds(1);
        int blasts0 = CombineMine.Blasts.Count;
        r.TakeDamage(30, GTHealth.DamageType.Blast, r.transform.position, Vector3.up, "Grenade");
        await Seconds(2);
        Expect(GSounds.Played.Contains("rm_rmine_predetonate"), "plays the predetonate warning");
        Expect(CombineMine.Blasts.Count > blasts0, "explodes about half a second after the blast");
        Expect(!r || r.IsDead, "is gone afterwards");
        Clear();
        await Step(5);
    }

    static async Awaitable BuriedScene()
    {
        Note("== buried rollermine pops out ==");
        var r = Spawn("buried", new Vector3(0, .2f, 0), buried: true);
        follow = r.transform;
        await Seconds(1.5f);
        Note("buried state: " + r.GetCurrentState());
        Expect(r.m_bBuried, "starts buried");
        PlaceGorilla(new Vector3(0, 0, 4));
        await Seconds(6);
        Note("states: " + Seen(r));
        Expect(!r.m_bBuried, "unburrows when the gorilla walks up");
        Expect(Saw(r, "COMBAT"), "and goes for it");
        PlaceGorilla(null);
        Clear();
        await Step(5);
    }

    static async Awaitable WaterScene()
    {
        Note("== rollermine in deep water ==");
        var water = new GameObject("Water").AddComponent<GPhysWaterVolume>();
        water.bounds = new Bounds(new Vector3(0, .5f, 20), new Vector3(6, 4, 6));
        Plugin.Instance.allWaterVolumes.Add(water);
        var r = Spawn("swimmer", new Vector3(0, .5f, 20));
        follow = r.transform;
        int blasts0 = CombineMine.Blasts.Count;
        await Seconds(2);
        Expect(CombineMine.Blasts.Count > blasts0 && (!r || r.IsDead), "explodes underwater");
        Plugin.Instance.allWaterVolumes.Clear();
        Object.Destroy(water.gameObject);
        Clear();
        await Step(5);
    }
}
