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

// Editor-only: runs the real AntlionGrub.cs in play mode (real physics, animator and HL2Props props) against a capsule "gorilla",
// records a video of every scene and checks what HL2's npc_antlion_grub would do in each one.
using GPhys.Types.Objects.Healers;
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

public static class AntlionGrubLiveFixture
{
    const string Key = "AntlionGrubLiveFixture.Run";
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
        Debug.Log("[grub live] " + line);
        if (!ok) failures.Add(what);
    }

    static void Note(string what) { report.AppendLine("     " + what); Debug.Log("[grub live] " + what); }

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
            if (follow && follow.gameObject.activeInHierarchy)
            {
                Vector3 at = follow.position + Vector3.up * .5f;
                Vector3 want = at + new Vector3(1.6f, 1.1f, -1.6f);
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

    static AntlionGrub Spawn(string name, Vector3 pos, Quaternion rot)
    {
        var g = (AntlionGrub)Plugin.Instance.SpawnAntlionGrub(pos, rot);
        g.name = name;
        Watch(g);
        return g;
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
            plugin.AntlionGrubPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/AntlionGrub_P.prefab");
            Expect(plugin.AntlionGrubPrefab, "grub prefab loads");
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

            await RestScene();
            await AgitateScene();
            await SquashScene();
            await RampScene();
            await LimpScene();
            await WallScene();
            await ShootScene();
            await ThrownScene();

            var logs = Log.Lines.ToArray().Where(l => l.StartsWith("warn") || l.StartsWith("error") || l.StartsWith("exception")).ToList();
            Expect(logs.Count == 0, "no warnings/errors from grub code" + (logs.Count > 0 ? ": " + string.Join(" | ", logs.Distinct().Take(6)) : ""));
            Note("sounds: " + string.Join(", ", GSounds.Played.ToArray().GroupBy(s => s).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count())));
            var missing = GSounds.Played.ToArray().Distinct().Where(s => !GSounds.Get(s)).ToList();
            Note("missing clips: " + (missing.Count == 0 ? "none" : string.Join(", ", missing)));
            Note("fx: " + string.Join(", ", FxStand.Counts.Select(kv => kv.Key + "x" + kv.Value)));
            Note("net effects: " + string.Join(", ", PhysNetworking.Effects.GroupBy(s => s).Select(g => g.Key + "x" + g.Count())));

            File.WriteAllText("live-frames.txt", frames.ToString());
            File.WriteAllText("live-trace.txt", trace.ToString());
            File.WriteAllText("live-report.txt", report.ToString());
            Debug.Log(failures.Count == 0 ? "Grub live fixture passed" : "Grub live fixture FAILED: " + string.Join("; ", failures));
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

    static Transform Bone(Component c, string n) => c.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);

    static float FacingError(AntlionGrub g)
    {
        var head = Bone(g, "antlionGrub.head");
        var tail = Bone(g, "antlionGrub.tail3") ?? Bone(g, "antlionGrub.tail2");
        if (!head || !tail) return 999;
        Vector3 d = Vector3.ProjectOnPlane(head.position - tail.position, g.transform.up);
        return Vector3.Angle(d, g.transform.forward);
    }

    static float Lowest(GameObject o)
    {
        float y = float.MaxValue;
        var baked = new Mesh();
        foreach (var r in o.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer || r.sharedMaterial && r.sharedMaterial.name.Contains("grubflare")) continue;
            if (r is SkinnedMeshRenderer smr)
            {
                smr.BakeMesh(baked, true);
                foreach (var v in baked.vertices) y = Mathf.Min(y, smr.transform.TransformPoint(v).y);
            }
            else if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh && mf.sharedMesh.isReadable)
                foreach (var v in mf.sharedMesh.vertices) y = Mathf.Min(y, r.transform.TransformPoint(v).y);
            else if (r.name != "grubflare1") y = Mathf.Min(y, r.bounds.min.y);
        }
        Object.Destroy(baked);
        return y;
    }

    static async Awaitable RestScene()
    {
        Note("== grub settles on the floor ==");
        var g = Spawn("grub", Vector3.zero, Quaternion.Euler(0, 30, 0));
        follow = g.transform;
        camera.transform.position = new Vector3(1.6f, 1.1f, -1.6f);
        PlaceGorilla(new Vector3(-5, 0, 0));
        await Seconds(1);
        float y0 = g.transform.position.y;
        await Seconds(8);
        Note($"state {g.GetCurrentState()}, root y {g.transform.position.y:F3}, mesh bottom {Lowest(g.gameObject):F3}, facing error {FacingError(g):F0} deg");
        Expect(Mathf.Abs(g.transform.position.y) < .05f && Mathf.Abs(g.transform.position.y - y0) < .01f, $"stays on the floor (root y {g.transform.position.y:F3})");
        Expect(Lowest(g.gameObject) > -.08f, $"no part of the mesh sinks into the floor (bottom {Lowest(g.gameObject):F3} m)");
        Expect(FacingError(g) < 25, $"the animated body lines up with the grub's forward ({FacingError(g):F0} deg off)");
        Expect(g.GetComponentsInChildren<Collider>(true).All(c => c.includeLayers.value == ~0), "every grub collider includes all layers");
        Expect(GSounds.Played.Any(s => s.Contains("agrub_idle")), "makes idle noises: " + string.Join(",", GSounds.Played.Distinct().Take(6)));
        Expect(!Saw(g, "AGITATED"), "a gorilla 5 m off doesn't bother it");
        PlaceGorilla(null);
        Clear();
        await Step(5);
    }

    static async Awaitable AgitateScene()
    {
        Note("== a nearby gorilla agitates it ==");
        var g = Spawn("nervous", Vector3.zero, Quaternion.identity);
        follow = g.transform;
        PlaceGorilla(new Vector3(0, 0, 4));
        await Seconds(1);
        Expect(g.GetCurrentState().Contains("IDLE"), "calm with the gorilla 4 m off");
        PlaceGorilla(new Vector3(0, 0, 1.1f));
        await Seconds(2);
        Expect(Saw(g, "AGITATED"), "squirms once the gorilla is within 6 ft");
        PlaceGorilla(null);
        Clear();
        await Step(5);
    }

    static async Awaitable SquashScene()
    {
        Note("== stepping on it squashes it and drops a nugget ==");
        GTHealth.Instance.maxHealth = 100;
        GTHealth.Instance.currentHealth = 30;
        var g = Spawn("squished", Vector3.zero, Quaternion.Euler(0, 130, 0));
        bool compared = false;
        follow = g.transform;
        PlaceGorilla(new Vector3(0, 0, 3));
        Battery.Pickups = 0;
        await Seconds(1);
        await Seconds(1.5f, () =>
        {
            if (!compared && g && g.GetCurrentState() == "Squashed") { compared = true; CompareBodies(g, Squashed()); }
            if (g && g.GetCurrentState() == "Squashed") { if (gorilla.activeSelf) PlaceGorilla(gorilla.transform.position - Vector3.up + Vector3.back * .8f); return; }
            gorilla.transform.position = Vector3.MoveTowards(gorilla.transform.position, new Vector3(0, 1, 0), 2.5f * Time.deltaTime);
        });
        Note("state: " + g.GetCurrentState() + ", spawned: " + string.Join(", ", HL2Props.Spawned));
        Expect(g.GetCurrentState() == "Squashed", "walking onto it squashes it");
        PlaceGorilla(null);
        var squashed = Squashed();
        Expect(compared, "the squashed body was there while the grub still was");
        var nugget = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "item_grubnugget");
        Expect(squashed, "leaves a squashed grub");
        Expect(nugget || Battery.Pickups > 0, "drops a nugget (or the gorilla scooped it up on the spot)");
        if (!nugget) Expect(GTHealth.Instance.currentHealth > 30, $"the scooped-up nugget healed ({GTHealth.Instance.currentHealth:F0})");
        await Seconds(3);
        if (squashed) Expect(Lowest(squashed.gameObject) > -.08f, $"the squashed body lands on the floor (bottom {Lowest(squashed.gameObject):F2} m)");
        if (squashed) Expect(squashed.GetComponentsInChildren<Collider>().All(c => c.includeLayers.value == ~0), "squashed body collides with all layers");
        if (squashed) await CheckDoll(squashed);
        if (nugget)
        {
            follow = nugget;
            Expect(Lowest(nugget.gameObject) > -.08f, $"the nugget lands on the floor (bottom {Lowest(nugget.gameObject):F2} m)");
            float hp = GTHealth.Instance.currentHealth;
            PlaceGorilla(nugget.position - Vector3.up * .3f);
            await Seconds(1);
            Expect(Battery.Pickups > 0 && GTHealth.Instance.currentHealth > hp, $"walking into the nugget heals ({hp:F0} -> {GTHealth.Instance.currentHealth:F0})");
            PlaceGorilla(null);
        }
        if (squashed) Object.Destroy(squashed.gameObject);
        GTHealth.Instance.currentHealth = 100000;
        Clear();
        await Step(5);
    }

    static Transform Squashed() => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "antlion_grub_squashed");

    static readonly Dictionary<string, Quaternion> shape = new();

    // straight after the squash the ragdoll has to be lying exactly like the live grub was
    static void CompareBodies(AntlionGrub g, Transform squashed)
    {
        if (!squashed) { Expect(false, "leaves a squashed grub to compare"); return; }
        float off = 0, turned = 0;
        int matched = 0;
        shape.Clear();
        foreach (var body in squashed.GetComponentsInChildren<Rigidbody>())
        {
            var bone = Bone(g, body.name);
            if (!bone) continue;
            matched++;
            shape[body.name] = body.transform.localRotation;
            off = Mathf.Max(off, Vector3.Distance(bone.position, body.transform.position));
            turned = Mathf.Max(turned, Quaternion.Angle(bone.rotation, body.transform.rotation));
        }
        Expect(matched == 18 && off < .1f && turned < 20, $"the squashed body lies where the grub lay ({matched} bones, at most {off:F3} m and {turned:F0} deg off)");
    }

    static async Awaitable CheckDoll(Transform squashed)
    {
        var bodies = squashed.GetComponentsInChildren<Rigidbody>();
        var joints = squashed.GetComponentsInChildren<CharacterJoint>();
        Expect(bodies.Length == 18 && joints.Length == 17, $"has bone physics ({bodies.Length} bodies, {joints.Length} joints)");
        var skin = squashed.GetComponentInChildren<SkinnedMeshRenderer>();
        Expect(skin.sharedMaterial.GetFloat("_Cull") == 0, "is drawn from both sides");
        float still = bodies.Max(b => b.linearVelocity.magnitude);
        Expect(still < .3f, $"settles instead of jittering (fastest bone {still:F2} m/s)");

        Transform head = bodies.First(b => b.name == "antlionGrub.head").transform, tail = bodies.First(b => b.name == "antlionGrub.tail3").transform;
        var before = Quaternion.Inverse(tail.rotation) * head.rotation;
        float bent = 0;
        follow = head;
        var grabbed = head.GetComponent<Rigidbody>();
        await Seconds(1.5f, () =>
        {
            grabbed.linearVelocity = Vector3.ClampMagnitude((new Vector3(0, 1f, 0) - grabbed.position) * 8, 3);
            bent = Mathf.Max(bent, Quaternion.Angle(before, Quaternion.Inverse(tail.rotation) * head.rotation));
        });
        Expect(bent > 15, $"bends when it's picked up by the head ({bent:F0} deg)");
        float gap = joints.Max(j => Vector3.Distance(j.transform.position, j.connectedBody.transform.TransformPoint(j.connectedAnchor)));
        Expect(gap < .04f, $"the joints hold together ({gap:F3} m apart at worst)");
        await Seconds(3);
        Expect(Lowest(squashed.gameObject) > -.08f, $"lands back on the floor (bottom {Lowest(squashed.gameObject):F2} m)");
        await Seconds(26);
        Expect(!squashed, "fades away on its own");
    }

    static async Awaitable LimpScene()
    {
        Note("== squashed with nothing touching it ==");
        AntlionGrub.sk_grubnugget_enabled.value = "0";
        var g = Spawn("limp", Vector3.zero, Quaternion.Euler(0, 70, 0));
        follow = g.transform;
        await Seconds(1);
        g.InputSquash(null);
        var squashed = Squashed();
        CompareBodies(g, squashed);
        await Seconds(2);
        var bodies = squashed.GetComponentsInChildren<Rigidbody>();
        float curl = new[] { "neck", "head", "tail1", "tail2", "tail3" }.Max(n => Quaternion.Angle(shape["antlionGrub." + n], bodies.First(b => b.name == "antlionGrub." + n).transform.localRotation));
        Expect(curl < 30, $"goes limp instead of curling itself up (spine moved {curl:F0} deg)");
        AntlionGrub.sk_grubnugget_enabled.value = "1";
        Clear();
        await Step(5);
    }

    static async Awaitable WallScene()
    {
        Note("== grub on a wall ==");
        var wall = Box(new Vector3(0, 1.5f, 1), new Vector3(3, 3, .2f), new Color(.4f, .38f, .33f));
        Physics.SyncTransforms();
        var g = Spawn("wall", new Vector3(0, 1.5f, .6f), Quaternion.LookRotation(Vector3.up, Vector3.back));
        g.transform.position = new Vector3(0, 1.5f, .6f);
        follow = g.transform;
        await Seconds(1);
        g.InputSquash(null);
        var squashed = Squashed();
        CompareBodies(g, squashed);
        await Seconds(3);
        float deepest = squashed.GetComponentsInChildren<Rigidbody>().Max(b => b.worldCenterOfMass.z);
        Expect(deepest < .9f && Lowest(squashed.gameObject) > -.08f, $"drops off the wall onto the floor (z {deepest:F2}, bottom {Lowest(squashed.gameObject):F2})");
        Object.Destroy(wall);
        scenery.Remove(wall);
        Clear();
        await Step(5);
    }

    static async Awaitable RampScene()
    {
        Note("== grub on a ramp ==");
        var ramp = Box(new Vector3(0, .5f, 10), new Vector3(3, .2f, 3), new Color(.4f, .38f, .33f));
        ramp.transform.rotation = Quaternion.Euler(-25, 0, 0);
        Physics.SyncTransforms();
        var g = Spawn("sloped", new Vector3(0, 1.4f, 10), Quaternion.identity);
        follow = g.transform;
        await Seconds(3);
        float tilt = Vector3.Angle(g.transform.up, ramp.transform.up);
        Note($"up vs ramp normal {tilt:F0} deg, facing error {FacingError(g):F0} deg");
        Expect(tilt < 12, $"lies flat against the slope ({tilt:F0} deg off the normal)");
        Expect(FacingError(g) < 25, $"still faces the way it animates on a slope ({FacingError(g):F0} deg)");
        g.InputSquash(null);
        var squashed = Squashed();
        CompareBodies(g, squashed);
        follow = squashed;
        await Seconds(2);
        var hips = squashed.GetComponentInChildren<Rigidbody>().worldCenterOfMass;
        Expect(hips.y > .02f, $"the squashed grub doesn't fall through the ramp or floor (y {hips.y:F2})");
        Object.Destroy(squashed.gameObject);
        Object.Destroy(ramp);
        scenery.Remove(ramp);
        Clear();
        await Step(5);
    }

    static async Awaitable ShootScene()
    {
        Note("== grub gets shot ==");
        var g = Spawn("shot", Vector3.zero, Quaternion.identity);
        follow = g.transform;
        await Seconds(1);
        int blood0 = FxStand.Counts.TryGetValue("blood", out var b) ? b : 0;
        g.TakeDamage(5, GTHealth.DamageType.Bullet, g.WorldSpaceCenter(), Vector3.up);
        await Seconds(2);
        Expect(g.IsDead || g.GetCurrentState() == "Squashed", "one bullet kills it (1 hp)");
        Expect((FxStand.Counts.TryGetValue("blood", out b) ? b : 0) > blood0, "bleeds yellow");
        Clear();
        await Step(5);
    }

    static async Awaitable ThrownScene()
    {
        Note("== a thrown box squashes it ==");
        var g = Spawn("bonked", Vector3.zero, Quaternion.identity);
        follow = g.transform;
        await Seconds(1);
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.transform.position = new Vector3(0, .3f, -2);
        box.transform.localScale = Vector3.one * .3f;
        var rb = box.AddComponent<Rigidbody>();
        rb.linearVelocity = new Vector3(0, 1.5f, 9f);
        await Seconds(2);
        Expect(g.GetCurrentState() == "Squashed", "a fast prop squashes it");
        Object.Destroy(box);
        Clear();
        await Step(5);
    }
}
