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
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using GorillaLocomotion;
using GPhys;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.Studio;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// films the real Advisor.cs: his clips, his shield, every attack, his damage rules and how he dies.
public static class AdvisorFixture
{
    const string Key = "GPhys.TestAdvisor";
    const float HU = .019f;
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    static string OutputRoot => Path.GetFullPath("AdvisorOutput");
    static readonly List<string> Done = new List<string>(), Failed = new List<string>();
    static readonly List<GameObject> Owned = new List<GameObject>();
    static Transform player, eye;
    static Material grid;
    static Advisor advisor;

    static void Check(bool valid, string what) => (valid ? Done : Failed).Add(what);
    static void Require(bool valid, string failure) { if (!valid) throw new InvalidOperationException(failure); }

    public static void Begin()
    {
        try
        {
            Directory.CreateDirectory(OutputRoot);
            var assets = Directory.GetFiles("Assets/BundledAssets", "*", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/'))
                .Where(p => !p.EndsWith(".meta") && !p.EndsWith(".hlsl") && !p.EndsWith(".cs") && !p.Contains("/Renderer/") && !p.Contains("/Shaders/")).ToArray();
            Require(BuildPipeline.BuildAssetBundles(OutputRoot, new[] { new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets } },
                BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64), "The fixture bundle did not build.");
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception failure)
        {
            File.WriteAllText(Path.Combine(OutputRoot, "result.txt"), "FAIL\n" + failure);
            EditorApplication.Exit(1);
        }
    }

    [InitializeOnLoadMethod]
    static void Listen() => EditorApplication.playModeStateChanged += state =>
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
        SessionState.SetBool(Key, false);
        Record();
    };

    static GameObject Track(GameObject go) { Owned.Add(go); return go; }

    static GameObject Block(Vector3 centre, Vector3 size, Color? tint = null)
    {
        var block = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
        block.transform.position = centre;
        block.transform.localScale = size;
        var renderer = block.GetComponent<Renderer>();
        renderer.material = new Material(grid) { mainTextureScale = new Vector2(size.x / 2f, size.z / 2f) };
        renderer.material.color = tint ?? new Color(.55f, .56f, .55f);
        return block;
    }

    static readonly List<Rigidbody> Props = new List<Rigidbody>();
    static void Junk(int count, float spread = 7f)
    {
        Props.Clear();
        for (int i = 0; i < count; i++)
        {
            float mass = new[] { 4f, 20f, 45f, 90f, 160f }[i % 5], size = .3f + mass / 220f;
            var box = Block(Quaternion.Euler(0f, i * 137f, 0f) * Vector3.forward * (1.5f + spread * i / count) + Vector3.up * size, Vector3.one * size, Color.HSVToRGB(.07f, .55f, .35f + i % 5 * .08f));
            var body = box.AddComponent<Rigidbody>();
            body.mass = mass;
            Props.Add(body);
        }
    }

    static void MakeStage()
    {
        var checks = new Texture2D(64, 64) { filterMode = FilterMode.Bilinear, anisoLevel = 8 };
        for (int x = 0; x < 64; x++)
            for (int y = 0; y < 64; y++)
                checks.SetPixel(x, y, x < 2 || y < 2 ? new Color(.35f, .35f, .35f) : (x < 32) == (y < 32) ? Color.white : new Color(.86f, .86f, .86f));
        checks.Apply();
        var sample = GameObject.CreatePrimitive(PrimitiveType.Cube);
        grid = new Material(sample.GetComponent<Renderer>().sharedMaterial) { mainTexture = checks };
        Object.Destroy(sample);
        foreach (var (turn, power, shadows) in new[] { (Quaternion.Euler(50f, -35f, 0f), 1.5f, LightShadows.Soft), (Quaternion.Euler(-20f, 140f, 0f), .7f, LightShadows.None) })
        {
            var light = new GameObject("light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = power;
            light.shadows = shadows;
            light.transform.rotation = turn;
        }
        new GameObject("late").AddComponent<FixtureLateFrame>();
        GlobalEffects.ScreenEffects.Instance = new GlobalEffects.ScreenEffects();
        var root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        root.name = "player";
        root.GetComponent<Renderer>().material.color = new Color(.15f, .45f, .9f);
        root.transform.localScale = new Vector3(.6f, .75f, .6f);
        var head = new GameObject("head").transform;
        head.SetParent(root.transform, false);
        head.localPosition = Vector3.up * .8f;
        var headCollider = head.gameObject.AddComponent<SphereCollider>();
        headCollider.radius = .1f;
        var rigid = root.AddComponent<Rigidbody>();
        rigid.isKinematic = true;
        player = root.transform;
        var tagger = root.AddComponent<GorillaTagger>();
        tagger.bodyCollider = root.GetComponent<CapsuleCollider>();
        tagger.headCollider = headCollider;
        tagger.rigidbody = rigid;
        GorillaTagger.Instance = tagger;
        GTPlayer.Instance.transform = player;
        GTPlayer.Instance.headCollider = headCollider;
        GTPlayer.Instance.bodyCollider = root.GetComponent<CapsuleCollider>();
        GTPlayer.Instance.playerRigidBody = rigid;
        GTHealth.Instance = root.AddComponent<GTHealth>();
        HEVSuit.Instance = root.AddComponent<HEVSuit>();
        root.AddComponent<AudioListener>();
        ControllerInputPoller.instance = new ControllerInputPoller();
        var watcher = new GameObject("eye", typeof(Camera)) { tag = "MainCamera" };
        watcher.GetComponent<Camera>().cullingMask = 0;
        eye = watcher.transform;
    }

    static void PutPlayer(float x, float z)
    {
        player.position = new Vector3(x, .75f, z);
        player.rotation = Quaternion.identity;
        GTHealth.Instance.currentHealth = 100f;
        Physics.SyncTransforms();
    }

    static async Task Cut(bool floor = true)
    {
        foreach (var go in Owned) if (go) Object.Destroy(go);
        Owned.Clear();
        foreach (var go in Plugin.Instance.createdObjects) if (go) Object.Destroy(go);
        Plugin.Instance.createdObjects.Clear();
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
        UnityEngine.Random.InitState(7);
        if (floor) Block(new Vector3(0f, -.5f, 0f), new Vector3(160f, 1f, 160f));
        PutPlayer(0f, 0f);
    }

    static async Task Spawn(Vector3 at, float yaw = 180f)
    {
        var go = Track(new GameObject("Advisor_P(Clone)"));
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        advisor = go.AddComponent<Advisor>();
        Plugin.SpawnedGNPCs_GNPCType.Add(advisor);
        for (int i = 0; i < 5; i++) await Awaitable.NextFrameAsync();
        Require(advisor.Rig && advisor.animator, "The Advisor built no body.");
    }

    static FieldInfo Field(string name)
    {
        for (var type = typeof(Advisor); type != null; type = type.BaseType)
            if (type.GetField(name, Any) is { } field) return field;
        throw new MissingFieldException(name);
    }
    static T Get<T>(string name) => (T)Field(name).GetValue(advisor);
    static void Set(string name, object value) => Field(name).SetValue(advisor, value);
    static object Call(string name, params object[] args) => typeof(Advisor).GetMethod(name, Any).Invoke(advisor, args);
    // everything off, so a take only shows the one thing it asked for.
    static void Hold(params string[] keep)
    {
        foreach (string timer in new[] { "nextSpit", "nextPull", "nextAvalanche", "throwReady" }) if (!keep.Contains(timer)) Set(timer, float.MaxValue);
    }

    static readonly string[] Only = (Environment.GetEnvironmentVariable("ADVISOR_CLIPS") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

    static async Task Frame(NpcClip clip, Vector3 camera, Vector3 look, string text, string still = null)
    {
        bool shot = false;
        eye.SetPositionAndRotation(camera, Quaternion.LookRotation(look - camera));
        FixtureLateFrame.Next = () => { clip.Capture(camera, look, "Combine Advisor  /  " + text, still); shot = true; };
        for (int i = 0; i < 3 && !shot; i++) await Awaitable.NextFrameAsync();
        Require(shot, "A frame was not drawn.");
    }

    static string Now => advisor ? advisor.GetCurrentState() + "  /  " + (advisor.animator ? advisor.animator.Current?.name : "-") + "  /  holding " + advisor.HeldCount : "dead";

    static async Task Roll(NpcClip clip, float seconds, Vector3 offset, string title, Action<int> tick = null, Func<bool> stop = null, params (int, string)[] stills)
    {
        Vector3 last = advisor.transform.position;
        for (int i = 0; i < Mathf.RoundToInt(seconds * 20f); i++)
        {
            if (stop != null && stop()) return;
            tick?.Invoke(i);
            if (advisor) last = advisor.transform.position;
            Vector3 look = Vector3.Lerp(last, player.position, .4f);
            await Frame(clip, look + offset, look, title + "  /  " + Now, stills.FirstOrDefault(s => s.Item1 == i).Item2);
        }
    }

    static async void Record()
    {
        int exit = 1;
        void Watch(string message, string stack, LogType type)
        {
            if (type is LogType.Exception or LogType.Error or LogType.Assert) Failed.Add("unity logged: " + message + " " + stack.Split('\n').FirstOrDefault(l => l.Contains("Advisor")));
        }
        Application.logMessageReceived += Watch;
        try
        {
            var bundle = AssetBundle.LoadFromFile(Path.Combine(OutputRoot, "gphys"));
            Require(bundle, "The fixture bundle did not load.");
            Plugin.Instance.NPCBundle = bundle;
            StudioAssets.Install(bundle);
            Time.captureFramerate = 20;
            MakeStage();
            string[] systems = { "Advisor_Psychic_Shield_Idle", "Advisor_Psychic_Beam", "Advisor_Psychic_Shove", "Advisor_Psychic_Blast", "blood_spurt_synth_01" };
            SourceEffects.Install(File.ReadAllBytes("SourceParticles.bytes"), systems);
            for (float until = Time.realtimeSinceStartup + 30f; !SourceEffects.Ready && Time.realtimeSinceStartup < until;) await Awaitable.NextFrameAsync();
            foreach (string name in systems) Check(SourceEffects.Has(name), "particle system " + name + " is in the pack");
            foreach (var (name, film) in new (string, Func<Task>)[]
            {
                ("gallery", Gallery), ("shield", Shield), ("spit", Spit), ("spit-close", SpitClose), ("pull-player", PullPlayer), ("pull-npc", PullNpc), ("avalanche", Avalanche),
                ("damage", Damage), ("room", Room), ("replica", Replica), ("fight", Fight), ("death", Death),
            })
            {
                if (Only.Length > 0 && !Only.Contains(name)) continue;
                float began = Time.realtimeSinceStartup;
                try { await film(); }
                catch (Exception failure) { Failed.Add(name + " broke: " + (failure.InnerException ?? failure)); }
                Done.Add($"{name} took {Time.realtimeSinceStartup - began:F0} s");
            }
            exit = 0;
        }
        catch (Exception failure) { Failed.Add(failure.ToString()); }
        finally
        {
            Application.logMessageReceived -= Watch;
            var text = new StringBuilder(Failed.Count == 0 ? "PASS\n" : "FAIL\n");
            foreach (string line in Failed.Distinct()) text.Append("FAILED  ").Append(line).Append('\n');
            foreach (string line in Done) text.Append("ok  ").Append(line).Append('\n');
            File.WriteAllText(Path.Combine(OutputRoot, "result.txt"), text.ToString());
            EditorApplication.Exit(exit);
        }
    }

    static async Task Gallery()
    {
        await Cut();
        PutPlayer(0f, -60f);
        await Spawn(new Vector3(0f, 4f, 0f), 0f);
        Check(advisor.Rig.Renderers.All(r => r.sharedMaterial.shader.name == StudioFace.BodyShaderName), "body and arms use the npc shader");
        Check(advisor.Rig.Renderers.All(r => r.sharedMaterial.GetTexture("_Base_Texture")), "every part has its texture");
        Check(advisor.Rig.Renderers.Length == 4, "body, skin, machinery and arms are all there");
        Done.Add("head sits at " + advisor.transform.InverseTransformPoint(advisor.Rig.Bone("advisor.head").position).ToString("F3") + ", mouth at " + advisor.transform.InverseTransformPoint(Get<Transform>("mouth").position).ToString("F3"));
        advisor.enabled = false;
        advisor.GetComponent<Rigidbody>().isKinematic = true;
        advisor.transform.SetPositionAndRotation(new Vector3(0f, 4f, 0f), Quaternion.identity);
        using var clip = new NpcClip(OutputRoot, "gallery");
        foreach (var sequence in advisor.animator.Library.Sequences)
        {
            if (sequence.name == "flinch") continue;
            advisor.animator.SetSequence(sequence.index, true);
            advisor.animator.PlaybackRate = 1f;
            float worst = 0f;
            Vector3 body = advisor.Rig.Bone("advisor.head").position;
            int frames = Mathf.Min(60, Mathf.RoundToInt(advisor.animator.SequenceDuration() * 20f));
            for (int i = 0; i < frames; i++)
            {
                await Frame(clip, new Vector3(-6f, 5.2f, 3.6f), new Vector3(0f, 4f, 0f), "clip " + sequence.name, i == frames / 2 ? "clip-" + sequence.name : null);
                Vector3 head = advisor.Rig.Bone("advisor.head").position;
                if (i > 10) worst = Mathf.Max(worst, Vector3.Distance(head, body));
                body = head;
            }
            Vector3 way = advisor.Rig.Bone("advisor.head").position - advisor.Rig.Bone("advisor.tail1").position;
            Check(way.z > .3f, $"{sequence.name} faces forward (head {way.z:F2} m ahead of the tail)");
            Check(worst < .45f, $"{sequence.name} does not pop (head moves {worst * 100f:F0} cm in the worst frame)");
        }
    }

    static async Task Shield()
    {
        await Cut();
        Junk(12);
        PutPlayer(0f, -9f);
        await Spawn(new Vector3(0f, 5f, 6f));
        Hold();
        int most = 0, front = 0, seen = 0;
        using (var clip = new NpcClip(OutputRoot, "shield"))
        {
            await Roll(clip, 6f, new Vector3(-11f, 3f, 1f), "wearing the furniture", i =>
            {
                most = Mathf.Max(most, advisor.HeldCount);
                if (i < 80) return;
                foreach (var body in Props)
                {
                    seen++;
                    if (Vector3.Dot(body.position - advisor.transform.position, player.position - advisor.transform.position) > 0f && body.position.y > 1.5f) front++;
                }
            }, null, (50, "shield-lift"), (110, "shield-up"));
            Check(most >= 9 && most <= 12, $"he picks up {most} of 12 boxes (10 heavy, 20 small)");
            Check(front > seen * .7f, $"{100 * front / Mathf.Max(1, seen)}% of it hangs in the air between him and you");
            Check(Get<bool>("enemyVisible"), "he still sees you past his own shield");
            var wall = Block(new Vector3(0f, 6f, -5f), new Vector3(30f, 12f, .5f));
            Physics.SyncTransforms();
            Call("GatherEnemy");
            Check(!Get<bool>("enemyVisible"), "but not through a wall");
            Object.DestroyImmediate(wall);
            Set("throwReady", 0f);
            float fastest = 0f, before = GTHealth.Instance.currentHealth;
            int throws = 0;
            string was = "";
            player.LookAt(new Vector3(advisor.transform.position.x, player.position.y, advisor.transform.position.z));
            await Roll(clip, 9f, new Vector3(-11f, 3f, 1f), "throwing it", i =>
            {
                string state = advisor.GetCurrentState();
                if (state != was && state == "ThrowThrow") throws++;
                was = state;
                foreach (var body in Props) fastest = Mathf.Max(fastest, body.linearVelocity.magnitude);
            }, null, (12, "throw-warn"), (18, "throw-out"), (24, "throw-hit"));
            Check(throws >= 2, $"he throws {throws} times in nine seconds");
            Check(fastest > 40f && fastest < 90f, $"the fastest box does {fastest:F0} m/s (vphysics stops at 76)");
            Check(GTHealth.Instance.currentHealth < before, $"getting hit costs {before - GTHealth.Instance.currentHealth:F0} health");
        }
    }

    static async Task Spit()
    {
        await Cut();
        PutPlayer(0f, -11f);
        await Spawn(new Vector3(0f, 5f, 5f));
        Hold("nextSpit");
        Set("nextSpit", Time.time + 1.5f);
        Antlion.LionSpit.Fired = Antlion.LionSpit.Hits = 0;
        using var clip = new NpcClip(OutputRoot, "spit");
        await Roll(clip, 9f, new Vector3(-9f, 2.5f, 3f), "nothing to throw, so he spits", null, null, (36, "spit"));
        Check(Antlion.LionSpit.Fired >= 2, $"he spits {Antlion.LionSpit.Fired} times in nine seconds");
        Check(Antlion.LionSpit.Hits >= 1, $"{Antlion.LionSpit.Hits} of the big ones reach you (closest {Antlion.LionSpit.Closest:F1} m)");
    }

    static async Task SpitClose()
    {
        await Cut();
        PutPlayer(0f, -11f);
        await Spawn(new Vector3(0f, 5f, 5f));
        Hold();
        for (int i = 0; i < 30; i++) await Awaitable.NextFrameAsync();
        Antlion.LionSpit.Hits = 0;
        Call("SpitThrow", player.position + Vector3.up * .4f);
        using var clip = new NpcClip(OutputRoot, "spit-close");
        for (int i = 0; i < 45; i++)
        {
            var balls = Object.FindObjectsByType<Antlion.LionSpit>(FindObjectsSortMode.None);
            Vector3 look = balls.Length > 0 ? balls.Aggregate(Vector3.zero, (sum, s) => sum + s.transform.position) / balls.Length : Antlion.LionSpit.LastHit;
            await Frame(clip, look + new Vector3(-1.5f, .35f, -.3f), look, "real spit", "spitclose-" + i.ToString("00"));
        }
    }

    static async Task PullPlayer()
    {
        await Cut();
        await Spawn(new Vector3(0f, 6f, 4f));
        Hold("nextPull");
        Set("spawnedAt", -100f);
        Set("nextPull", 0f);
        GPhysGorTag.isInVehicle = false;
        GTPlayer.Instance.locomotionEnabledLayers = 1;
        bool held = false, stuck = false;
        float top = 0f, health = GTHealth.Instance.currentHealth, began = Time.time, fed = -1f;
        using var clip = new NpcClip(OutputRoot, "pull-player");
        await Roll(clip, 9f, new Vector3(-6.5f, 1.5f, 1f), "come here", i =>
        {
            if (advisor.Pulling) { held = true; stuck |= GPhysGorTag.isInVehicle && GTPlayer.Instance.locomotionEnabledLayers == 0; top = Mathf.Max(top, player.position.y); }
            if (fed < 0f && GTHealth.Instance.currentHealth < health) fed = Time.time - began;
            if (held && !advisor.Pulling) player.position += Vector3.down * Mathf.Min(.4f, player.position.y - .75f);
        }, null, (25, "pull-start"), (45, "pull-reel"), (60, "pull-feed"), (70, "pull-feed-2"));
        Check(held && stuck, "he takes your legs away while he pulls");
        Check(top > 2.5f, $"you go up {top - .75f:F1} m");
        Check(Mathf.Abs(GTHealth.Instance.currentHealth - 50f) < .5f, $"he takes half of what you have ({health:F0} to {GTHealth.Instance.currentHealth:F0}, {fed:F1} s in)");
        Check(!GPhysGorTag.isInVehicle && GTPlayer.Instance.locomotionEnabledLayers == 1, "and you can walk again afterwards");
        Check(Get<float>("nextPull") > Time.time + 5f, "he waits before doing it again");

        // interrupting him
        PutPlayer(0f, advisor.transform.position.z - 3f);
        advisor.transform.position = new Vector3(0f, 6f, advisor.transform.position.z);
        Set("nextPull", 0f);
        for (int i = 0; i < 80 && !advisor.Pulling; i++) { PutPlayer(advisor.transform.position.x, advisor.transform.position.z - 3f); await Awaitable.NextFrameAsync(); }
        bool again = advisor.Pulling;
        advisor.TakeDamage(5f, GTHealth.DamageType.Bullet);
        Check(again && !advisor.Pulling && !GPhysGorTag.isInVehicle, "shooting him makes him drop you");
    }

    static async Task PullNpc()
    {
        await Cut();
        PutPlayer(0f, -500f);
        await Spawn(new Vector3(0f, 6f, 3f));
        Hold("nextPull");
        Set("spawnedAt", -100f);
        Set("nextPull", 0f);
        var victim = Track(GameObject.CreatePrimitive(PrimitiveType.Capsule));
        victim.name = "victim";
        victim.transform.position = Vector3.up;
        var npc = victim.AddComponent<FixtureVictim>();
        Plugin.SpawnedGNPCs_GNPCType.Add(npc);
        await Awaitable.NextFrameAsync();
        bool caught = false;
        float top = 0f;
        using var clip = new NpcClip(OutputRoot, "pull-npc");
        for (int i = 0; i < 180; i++)
        {
            caught |= npc.IsBarnacleCaptive;
            top = Mathf.Max(top, victim.transform.position.y);
            Vector3 look = Vector3.Lerp(advisor.transform.position, victim.transform.position, .5f);
            await Frame(clip, look + new Vector3(-7f, 1.5f, 0f), look, "npcs too  /  " + Now, i == 70 ? "pull-npc" : null);
        }
        Check(caught && top > 2.5f, $"he pulls npcs up as well ({top:F1} m)");
        Check(npc.CurrentHealth < 60f, $"and feeds on them (health {npc.CurrentHealth:F0})");
        Check(!npc.IsBarnacleCaptive && !npc.disableThinking && victim.transform.position.y < 1.2f, $"then they land on the floor and get their brain back ({victim.transform.position.y:F1} m)");
    }

    static async Task Avalanche()
    {
        await Cut();
        Junk(12);
        PutPlayer(0f, -10f);
        await Spawn(new Vector3(0f, 5f, 4f));
        Hold();
        using var clip = new NpcClip(OutputRoot, "avalanche");
        await Roll(clip, 4f, new Vector3(-12f, 3f, 0f), "avalanche");
        int had = advisor.HeldCount;
        Set("nextAvalanche", 0f);
        var states = new HashSet<string>();
        float lowest = 99f, near = 99f, blast = 0f, before = GTHealth.Instance.currentHealth;
        await Roll(clip, 7f, new Vector3(-12f, 3f, 0f), "avalanche", i =>
        {
            states.Add(advisor.GetCurrentState());
            if (advisor.GetCurrentState().StartsWith("Aval")) lowest = Mathf.Min(lowest, advisor.transform.position.y);
            foreach (var body in Props) { near = Mathf.Min(near, Vector3.Distance(body.position, player.position)); blast = Mathf.Max(blast, body.linearVelocity.magnitude); }
        }, null, (20, "avalanche-down"), (45, "avalanche-scream"), (56, "avalanche-wave"), (62, "avalanche-hit"));
        Check(states.Contains("AvalancheDescending") && states.Contains("AvalancheWarning") && states.Contains("AvalancheShockwave"), "he comes down, screams, and lets it go (" + string.Join(", ", states) + ")");
        Check(lowest < 3.6f, $"he comes down to {lowest:F1} m first");
        Check(near < 3f && blast > 10f, $"{had} boxes come at you, up to {blast:F0} m/s, the closest {near:F1} m away");
        Check(GTHealth.Instance.currentHealth >= before - 60f, $"it hurts but isnt a one hit kill ({before - GTHealth.Instance.currentHealth:F0})");
    }

    static async Task Damage()
    {
        await Cut();
        Junk(8);
        PutPlayer(0f, -12f);
        await Spawn(new Vector3(0f, 5f, 4f));
        Hold();
        for (int i = 0; i < 50; i++) await Awaitable.NextFrameAsync();
        float Hit(float amount, GTHealth.DamageType type)
        {
            float was = advisor.CurrentHealth;
            Set("invulnerableUntil", 0f);
            Get<List<(float, float)>>("hurts").Clear();
            advisor.TakeDamage(amount, type);
            return was - advisor.CurrentHealth;
        }
        Check(Mathf.Approximately(advisor.maxHealth, 105f), "105 health");
        Check(Mathf.Approximately(Hit(10f, GTHealth.DamageType.Bullet), 1f), "a small hit takes one");
        Check(Mathf.Approximately(Hit(24f, GTHealth.DamageType.Bullet), 6f), "a 24 takes a quarter");
        Check(Mathf.Approximately(Hit(400f, GTHealth.DamageType.Bullet), 7f), "nothing takes more than a fifteenth");
        int had = advisor.HeldCount;
        Check(had > 0 && Hit(100f, GTHealth.DamageType.Blast) == 0f && advisor.HeldCount == 0, $"the first explosion only costs him his {had} boxes");
        for (int i = 0; i < 40; i++) await Awaitable.NextFrameAsync();
        Check(advisor.HeldCount == 0, "and he cant pick them straight back up");
        Check(Mathf.Approximately(Hit(100f, GTHealth.DamageType.Blast), 8f), "the second one takes eight");
        Check(advisor.GetCurrentState() == "Retreat", "eight in five seconds makes him back off");
        float left = advisor.CurrentHealth;
        advisor.TakeDamage(50f, GTHealth.DamageType.Bullet);
        Check(Mathf.Approximately(left, advisor.CurrentHealth), "and nothing hurts him for three seconds");
        float gap = Vector3.Distance(advisor.transform.position, player.position);
        using var clip = new NpcClip(OutputRoot, "retreat");
        await Roll(clip, 4f, new Vector3(-14f, 4f, 2f), "backing off");
        Check(Vector3.Distance(advisor.transform.position, player.position) > gap + 2f, $"he gets away from you ({gap:F0} to {Vector3.Distance(advisor.transform.position, player.position):F0} m)");
    }

    static async Task Room()
    {
        await Cut();
        Block(new Vector3(0f, 6f, 13f), new Vector3(26f, 12f, 1f), new Color(.5f, .45f, .4f));
        Block(new Vector3(0f, 6f, -13f), new Vector3(26f, 12f, 1f), new Color(.5f, .45f, .4f));
        Block(new Vector3(13f, 6f, 0f), new Vector3(1f, 12f, 26f), new Color(.5f, .45f, .4f));
        Block(new Vector3(-13f, 6f, 0f), new Vector3(1f, 12f, 26f), new Color(.5f, .45f, .4f));
        Block(new Vector3(0f, 9f, 0f), new Vector3(26f, .5f, 26f));
        Junk(6, 5f);
        PutPlayer(-6f, -6f);
        await Spawn(new Vector3(0f, 4f, 3f));
        float out_ = 0f, low = 99f, high = 0f;
        for (int i = 0; i < 20 * 25; i++)
        {
            await Awaitable.NextFrameAsync();
            GTHealth.Instance.currentHealth = 100f;
            Vector3 at = advisor.transform.position;
            out_ = Mathf.Max(out_, Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.z)));
            low = Mathf.Min(low, at.y);
            high = Mathf.Max(high, at.y);
            Require(float.IsFinite(at.x), "he flew off to nowhere");
        }
        Check(out_ < 12.2f && low > .5f && high < 8.8f, $"25 s in a small room and he stays in it ({out_:F1} m out, {low:F1} to {high:F1} m up)");
    }

    // what somebody else sees: only the packet, none of the brain.
    static async Task Replica()
    {
        await Cut();
        Junk(6);
        PutPlayer(0f, -10f);
        await Spawn(new Vector3(0f, 5f, 4f));
        for (int i = 0; i < 60; i++) await Awaitable.NextFrameAsync();
        var data = new Dictionary<string, object>();
        ((IGPhysObservable)advisor).OnGPhysSerializeView(data);
        Check(data.TryGetValue("advisor.pose", out var pose) && pose is byte[] { Length: 26 }, "his pose packet is 26 bytes");
        ((IGPhysObservable)advisor).OnGPhysDeserializeView(new Dictionary<string, object> { ["advisor.pose"] = new byte[] { 1, 2, 3 } });
        ((IGPhysObservable)advisor).OnGPhysDeserializeView(new Dictionary<string, object> { ["advisor.pose"] = "rubbish" });
        Check(true, "a broken packet does nothing");
    }

    static async Task Fight()
    {
        await Cut();
        Junk(14, 10f);
        PutPlayer(0f, -6f);
        await Spawn(new Vector3(0f, 5f, 12f));
        var states = new Dictionary<string, int>();
        float top = 0f, low = 99f, high = 0f, tilt = 0f, far = 0f;
        using var clip = new NpcClip(OutputRoot, "fight");
        for (int i = 0; i < 20 * 45; i++)
        {
            if (!advisor.Pulling && player.position.y > .75f) player.position += Vector3.down * Mathf.Min(.4f, player.position.y - .75f);
            if (!advisor.Pulling) player.position += new Vector3(Mathf.Sin(i * .02f), 0f, Mathf.Cos(i * .013f)) * .08f;
            player.LookAt(new Vector3(advisor.transform.position.x, player.position.y, advisor.transform.position.z));
            GTHealth.Instance.currentHealth = Mathf.Max(GTHealth.Instance.currentHealth, 40f);
            string state = advisor.GetCurrentState();
            states[state] = states.TryGetValue(state, out int n) ? n + 1 : 1;
            top = Mathf.Max(top, advisor.Velocity.magnitude);
            low = Mathf.Min(low, advisor.transform.position.y);
            high = Mathf.Max(high, advisor.transform.position.y);
            tilt = Mathf.Max(tilt, Vector3.Angle(advisor.transform.up, Vector3.up));
            far = Mathf.Max(far, Vector3.Distance(advisor.transform.position, player.position));
            if (i % 2 == 1) { await Awaitable.NextFrameAsync(); continue; } // half the frames is plenty to watch
            Vector3 look = Vector3.Lerp(advisor.transform.position, player.position, .45f);
            Vector3 side = Vector3.Cross(Vector3.up, (advisor.transform.position - player.position).normalized).normalized;
            float back = Mathf.Max(9f, Vector3.Distance(advisor.transform.position, player.position) * .8f);
            await Frame(clip, look + side * back + Vector3.up * 2.5f, look, "forty five seconds with him  /  " + Now, i % 100 == 50 ? "fight-" + i : null);
        }
        Check(new[] { "Throw", "Pull", "Avalanche" }.Count(kind => states.Keys.Any(s => s.StartsWith(kind))) >= 2, "left alone he mixes it up: " + string.Join(", ", states.Select(s => s.Key + " " + s.Value / 20f + "s")));
        Check(low > .6f && high < 16f && far < 45f, $"he stays between {low:F1} and {high:F1} m up, never more than {far:F0} m away");
        Check(top > 3f && top < 40f && tilt < 70f, $"top speed {top:F1} m/s, leaning up to {tilt:F0} degrees");
    }

    static async Task Death()
    {
        await Cut();
        Junk(6);
        PutPlayer(0f, -12f);
        await Spawn(new Vector3(0f, 6f, 2f));
        Hold();
        for (int i = 0; i < 40; i++) await Awaitable.NextFrameAsync();
        advisor.ForceKill();
        await Awaitable.NextFrameAsync();
        var corpse = GameObject.Find("Advisor_Ragdoll");
        Check(corpse && corpse.GetComponentsInChildren<Rigidbody>().Length == 11, "he leaves a body with eleven joints in it");
        var middle = corpse.GetComponentInChildren<Rigidbody>();
        float fastest = 0f;
        using var clip = new NpcClip(OutputRoot, "death");
        for (int i = 0; i < 140; i++)
        {
            foreach (var body in corpse.GetComponentsInChildren<Rigidbody>()) if (i > 80) fastest = Mathf.Max(fastest, body.linearVelocity.magnitude);
            Vector3 look = middle.position;
            await Frame(clip, new Vector3(-8f, 3f, -3f), look, "dead", i is 8 or 30 or 60 or 130 ? "death-" + i : null);
        }
        Check(middle.position.y is > 0f and < 2f, $"it ends up on the floor ({middle.position.y:F1} m)");
        Check(fastest < 15f, $"and does not freak out ({fastest:F0} m/s)");
        Check(Props.All(p => p && p.useGravity), "everything he held is just furniture again");
    }
}
