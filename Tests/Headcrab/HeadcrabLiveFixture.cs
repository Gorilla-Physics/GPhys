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
using GorillaLocomotion;
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

public static class HeadcrabLiveFixture
{
    const string Prefabs = "Assets/BundledAssets/GPhys/Prefabs/";
    const string SessionKey = "GPhys.HeadcrabLiveTest";
    const int Fps = 30;
    static readonly BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static readonly StringBuilder Report = new();
    static readonly List<string> Failures = new();
    static string output;

    public static void CompileCheck() => EditorApplication.Exit(0);

    public static void Begin()
    {
        HeadcrabAnimStates.Run();
        SessionState.SetBool(SessionKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(SessionKey, false)) return;
            SessionState.SetBool(SessionKey, false);
            Run();
        };
    }


    static GameObject floor, player;
    static NavMeshDataInstance nav;

    static void BuildWorld()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.45f, .5f, .58f);
        RenderSettings.ambientEquatorColor = new Color(.3f, .3f, .3f);
        RenderSettings.ambientGroundColor = new Color(.15f, .13f, .12f);
        var sun = new GameObject("sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.5f; sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50, -30, 0);

        floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "floor";
        floor.transform.position = new Vector3(0, -.25f, 0);
        floor.transform.localScale = new Vector3(30, .5f, 30);
        floor.GetComponent<Renderer>().material.color = new Color(.36f, .37f, .36f);
        for (int i = -14; i <= 14; i += 2)
        {
            var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(strip.GetComponent<Collider>());
            strip.transform.position = new Vector3(0, .001f, i);
            strip.transform.localScale = new Vector3(30, .002f, 1);
            strip.GetComponent<Renderer>().material.color = new Color(.3f, .31f, .3f);
        }
        var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new List<NavMeshBuildSource>
        {
            new() { shape = NavMeshBuildSourceShape.Box, size = Vector3.one, transform = floor.transform.localToWorldMatrix }
        }, new Bounds(Vector3.zero, new Vector3(32, 6, 32)), Vector3.zero, Quaternion.identity);
        nav = NavMesh.AddNavMeshData(data);
        new GameObject("listener").AddComponent<AudioListener>();
    }

    static void MakePlayer(Vector3 at)
    {
        if (player) Object.Destroy(player);
        player = new GameObject("player");
        player.transform.position = at;
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "body"; body.transform.SetParent(player.transform, false);
        body.transform.localPosition = Vector3.up * .45f; body.transform.localScale = new Vector3(.5f, .45f, .5f);
        body.GetComponent<Renderer>().material.color = new Color(.25f, .45f, .75f);
        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "head"; head.transform.SetParent(player.transform, false);
        head.transform.localPosition = Vector3.up * 1.1f; head.transform.localScale = Vector3.one * .3f;
        head.GetComponent<Renderer>().material.color = new Color(.85f, .7f, .55f);
        var rb = player.AddComponent<Rigidbody>(); rb.isKinematic = true;
        var tagger = player.AddComponent<GorillaTagger>();
        tagger.bodyCollider = body.GetComponent<Collider>();
        tagger.headCollider = head.GetComponent<Collider>();
        tagger.rigidbody = rb;
        GorillaTagger.Instance = tagger;
        GTPlayer.Instance.headCollider = tagger.headCollider;
        GTPlayer.Instance.bodyCollider = tagger.bodyCollider;
        GTPlayer.Instance.transform = player.transform;
        GTHealth.Instance = player.AddComponent<GTHealth>();
    }

    static Headcrab Spawn(HeadcrabType type, Vector3 at, float yaw)
    {
        string prefab = type switch { HeadcrabType.Fast => "Headcrab_P", HeadcrabType.Poison => "PoisonHeadcrab_P", HeadcrabType.Baby => "BabyHeadcrab_P", _ => "SlowHeadcrab_P" };
        var p = GPhys.Plugin.Instance;
        p.HeadcrabCounterpart = Load("Ragdolls/HeadcrabRagdoll_P");
        p.SlowHeadcrabCounterpart = Load("Ragdolls/SlowHeadcrabRagdoll_P");
        p.PoisonHeadcrabCounterpart = Load("Ragdolls/PoisonHeadcrabRagdoll_P");
        p.BabyHeadcrabCounterpart = Load("Ragdolls/BabyHeadcrabRagdoll_P");
        var go = Object.Instantiate(Load(prefab), at, Quaternion.Euler(0, yaw, 0));
        var ai = go.AddComponent<Headcrab>();
        ai.rb = go.GetComponent<Rigidbody>();
        ai.bodyCollider = go.GetComponent<Collider>();
        ai.animator = go.GetComponentInChildren<Animator>();
        ai.audioSource = go.GetComponent<AudioSource>() ?? go.AddComponent<AudioSource>();
        ai.groundCheckPoint = go.transform;
        if (ai.jumpCurve == null || ai.jumpCurve.length == 0) ai.jumpCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        ai.player = player ? player.transform : null;
        ai.headcrabType = type;
        ai.ApplyHeadcrab();
        return ai;
    }

    static GameObject Load(string name)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + name + ".prefab");
        if (!go) throw new InvalidOperationException($"missing prefab {name}");
        return go;
    }

    static GameObject MakeRagdoll(Headcrab crab, Vector3 velocity)
    {
        var src = (GameObject)typeof(GPhys.Abstracts.GNPC).GetField("RagdollCounterpart", Any).GetValue(crab);
        if (!src) return null;
        var doll = Object.Instantiate(src, crab.transform.position, crab.transform.rotation);
        doll.name = "fixture:ragdoll";
        foreach (var bone in doll.GetComponentsInChildren<Transform>())
        {
            var match = crab.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == bone.name && t != crab.transform);
            if (match) { bone.localPosition = match.localPosition; bone.localRotation = match.localRotation; }
        }
        foreach (var rb in doll.GetComponentsInChildren<Rigidbody>()) { rb.isKinematic = false; rb.linearVelocity = velocity; }
        foreach (var r in crab.GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (var c in crab.GetComponentsInChildren<Collider>()) c.enabled = false;
        return doll;
    }


    sealed class Shot : IDisposable
    {
        readonly GoldSrcCampaignVideo.Frames frames;
        public readonly string Name;
        public readonly HashSet<string> Scheds = new(), Acts = new();
        public float MinHealth = 100, TopY = float.MinValue, MinBodyY = float.MaxValue, MinCrabY = float.MaxValue;
        public readonly HashSet<string> Clips = new();
        public Shot(string name)
        {
            Name = name;
            frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, name, "frames"), 60f, false, 1280, 720);
            frames.CaptureCamera.cullingMask = ~0;
            frames.CaptureCamera.backgroundColor = new Color(.08f, .09f, .11f);
            frames.CaptureCamera.fieldOfView = 50;
        }
        public void Track(Headcrab crab)
        {
            if (!crab) return;
            Scheds.Add(crab.GetCurrentState());
            Acts.Add(typeof(Headcrab).GetField("m_eActivity", Any).GetValue(crab).ToString());
            TopY = Mathf.Max(TopY, crab.transform.position.y);
            MinCrabY = Mathf.Min(MinCrabY, crab.transform.position.y);
            if (crab.animator)
                foreach (var ci in crab.animator.GetCurrentAnimatorClipInfo(0)) if (ci.clip) Clips.Add(ci.clip.name);
            var body = crab.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.EndsWith("BodyControl") || t.name == "HCblack.body");
            if (body && !crab.IsDead) MinBodyY = Mathf.Min(MinBodyY, body.position.y);
            if (GTHealth.Instance) MinHealth = Mathf.Min(MinHealth, GTHealth.Instance.currentHealth);
        }
        public void Capture(Vector3 focus, Vector3 offset) =>
            frames.Capture(focus + offset, Quaternion.LookRotation(-offset));
        public void Dispose()
        {
            frames.Dispose();
            Report.AppendLine($"[{Name}] scheds: {string.Join(", ", Scheds)}");
            Report.AppendLine($"[{Name}] acts: {string.Join(", ", Acts)}");
            Report.AppendLine($"[{Name}] clips: {string.Join(", ", Clips)}");
            Report.AppendLine($"[{Name}] player min health {MinHealth:0.#}, crab peak height {TopY:0.00} m");
        }
    }

    static void Check(bool ok, string what)
    {
        Report.AppendLine((ok ? "  ok   " : "  FAIL ") + what);
        if (!ok) Failures.Add(what);
    }

    static async Awaitable Frames(Shot shot, int count, Func<int, (Vector3 focus, Vector3 offset)> cam, Headcrab crab, Action<int> each = null)
    {
        for (int i = 0; i < count; i++)
        {
            each?.Invoke(i);
            shot.Track(crab);
            var (f, o) = cam(i);
            shot.Capture(f, o);
            await Awaitable.NextFrameAsync();
        }
    }

    static void Clear()
    {
        foreach (var c in Object.FindObjectsByType<Headcrab>(FindObjectsSortMode.None)) Object.Destroy(c.gameObject);
        foreach (var r in Object.FindObjectsByType<GPhys.Types.Objects.Ragdoll>(FindObjectsSortMode.None)) Object.Destroy(r.gameObject);
        foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            if (go.name.StartsWith("fixture:")) Object.Destroy(go);
        GPhys.Types.FlameManager.Burning.Clear();
    }


    static async Awaitable Attack(HeadcrabType type, string name, int frames)
    {
        Clear();
        MakePlayer(new Vector3(0, 0, 3.2f));
        await Awaitable.WaitForSecondsAsync(.4f);
        var crab = Spawn(type, Vector3.zero, 0);
        using var shot = new Shot(name);
        await Frames(shot, frames, i =>
        {
            var c = crab ? crab.transform.position : Vector3.zero;
            var mid = Vector3.Lerp(c, player.transform.position, .5f) + Vector3.up * .25f;
            return (mid, new Vector3(3.1f, 1.1f, -.4f));
        }, crab, i =>
        {
            if (i != 10 || !crab) return;
            var see = (bool)typeof(Headcrab).GetMethod("QuerySee", Any).Invoke(crab, new object[] { player.transform });
            var fov = typeof(Headcrab).GetField("m_flFieldOfView", Any).GetValue(crab);
            var eye = crab.EyePosition(); var head = GorillaTagger.Instance.headCollider.transform.position;
            string blocker = Physics.Linecast(eye, head, out var h, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? h.collider.name + " on " + h.transform.root.name : "nothing";
            Report.AppendLine($"  info {name}: sees player {see}, fov {fov}, fwd {crab.transform.forward}, eye {eye}, blocker {blocker}, layer {crab.gameObject.layer}");
        });
        Check(shot.MinHealth < 100, $"{name}: the crab hurt the player (health {shot.MinHealth:0.#})");
        Check(shot.TopY > .15f, $"{name}: the leap left the ground (peak {shot.TopY:0.00} m)");
        Check(shot.Scheds.Any(s => s.Contains("RangeAttack")), $"{name}: ran a leap attack schedule");
        if (type == HeadcrabType.Poison)
            Check(shot.Clips.Contains("headcrabblack_RangeAttack1"), $"{name}: attack played the full Tele_Attack_a clip, not the leap-only Jump");
        if (type == HeadcrabType.Poison)
            Check(shot.Acts.Contains("ThreatDisplay") || shot.Scheds.Any(s => s.Contains("Threat")), $"{name}: poison crab rattled its threat display first");
    }

    static async Awaitable Turn()
    {
        Clear();
        MakePlayer(new Vector3(-.6f, 0, -2.6f));
        await Awaitable.NextFrameAsync();
        var crab = Spawn(HeadcrabType.Normal, Vector3.zero, 0);
        void Know()
        {
            typeof(Headcrab).GetField("m_hEnemy", Any).SetValue(crab, player.transform);
            typeof(Headcrab).GetField("m_vecEnemyLKP", Any).SetValue(crab, player.transform.position);
            typeof(Headcrab).GetField("m_flEnemyLastSeen", Any).SetValue(crab, Time.time);
        }
        using var shot = new Shot("turn");
        await Frames(shot, 150, i => (crab ? crab.transform.position + Vector3.up * .15f : Vector3.zero, new Vector3(1.4f, 1.1f, 1.0f)), crab, i =>
        {
            if (i == 2 && crab) { Know(); crab.ForceChangeState("CombatFace"); }
        });
        Check(shot.Acts.Contains("TurnLeft") || shot.Acts.Contains("TurnRight"), "turn: played a turn sequence while facing round");
    }

    static async Awaitable Drown()
    {
        Clear();
        MakePlayer(new Vector3(0, 0, 40));
        var water = GameObject.CreatePrimitive(PrimitiveType.Cube);
        water.name = "fixture:water"; water.layer = 4;
        water.transform.position = new Vector3(0, .25f, 0); water.transform.localScale = new Vector3(2, .5f, 2);
        water.GetComponent<Collider>().isTrigger = true;
        water.GetComponent<Renderer>().enabled = false;
        var pool = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pool.name = "fixture:pool"; Object.Destroy(pool.GetComponent<Collider>());
        pool.transform.position = new Vector3(0, .003f, 0); pool.transform.localScale = new Vector3(2, .006f, 2);
        pool.GetComponent<Renderer>().material.color = new Color(.12f, .3f, .55f);
        await Awaitable.NextFrameAsync();
        var crab = Spawn(HeadcrabType.Normal, new Vector3(0, .6f, 0), 30);
        crab.rb.isKinematic = false;
        using var shot = new Shot("drown");
        await Frames(shot, 240, i => (new Vector3(0, .2f, 0), new Vector3(1.6f, 1.0f, -1.2f)), crab);
        Check(shot.Scheds.Contains("HeadcrabDrown") || shot.Acts.Contains("Drown"), "drown: water made it drown");
    }

    static async Awaitable Burrow()
    {
        Clear();
        MakePlayer(new Vector3(0, 0, 40));
        await Awaitable.NextFrameAsync();
        var crab = Spawn(HeadcrabType.Normal, Vector3.zero, 20);
        using var shot = new Shot("burrow");
        await Frames(shot, 300, i => (Vector3.up * .1f, new Vector3(1.2f, .8f, -.9f)), crab, i =>
        {
            if (i == 20 && crab) crab.ForceChangeState("BurrowImmediate");
            if (i == 170 && crab) crab.ForceChangeState("Unburrow");
        });
        Check(shot.Acts.Contains("BurrowIn"), "burrow: played BurrowIn");
        Check(shot.Acts.Contains("BurrowOut"), "burrow: played BurrowOut");
        Check(shot.MinBodyY < 0f && shot.MinBodyY > -.5f, $"burrow: body sank into the ground, not through the world (lowest body bone y {shot.MinBodyY:0.000} m)");
        Check(shot.MinCrabY > -.1f, $"burrow: the crab stayed put while burrowed (lowest origin y {shot.MinCrabY:0.000} m)");
        Check(!shot.Scheds.Contains("HeadcrabFallToGround"), "burrow: came out standing, didn't have to fall back to the ground");
    }

    static async Awaitable LeapDeath()
    {
        Clear();
        MakePlayer(new Vector3(0, 0, 3.2f));
        await Awaitable.WaitForSecondsAsync(.4f);
        var crab = Spawn(HeadcrabType.Normal, Vector3.zero, 0);
        GameObject doll = null;
        Vector3 deathVelocity = default, deathPos = default;
        using var shot = new Shot("leap-death");
        await Frames(shot, 240, i =>
        {
            Vector3 f = doll ? doll.GetComponentInChildren<Rigidbody>().worldCenterOfMass : crab ? crab.transform.position : Vector3.zero;
            return (doll ? f + Vector3.up * .2f : Vector3.Lerp(f, player.transform.position, .35f) + Vector3.up * .2f, new Vector3(3.4f, 1.3f, -1.2f));
        }, crab, i =>
        {
            if (doll || !crab || crab.IsDead) return;
            var head = GorillaTagger.Instance.headCollider.transform.position;
            if (crab.transform.position.y > .35f && Vector3.Distance(crab.transform.position, head) > .7f && crab.rb.linearVelocity.magnitude > 1.5f)
            {
                deathVelocity = crab.rb.linearVelocity;
                deathPos = crab.transform.position;
                crab.TakeDamage(100, GTHealth.DamageType.Bullet, crab.transform.position, -crab.transform.forward);
                doll = MakeRagdoll(crab, deathVelocity);
            }
        });
        Check(doll, "leap-death: killed in the air and swapped to its ragdoll");
        if (doll)
        {
            var rb = doll.GetComponentInChildren<Rigidbody>();
            float y = rb.worldCenterOfMass.y;
            Check(y > -.05f && y < .4f, $"leap-death: ragdoll came to rest on the floor (com {y:0.00} m)");
            Check(rb.linearVelocity.magnitude < .3f, $"leap-death: ragdoll settled ({rb.linearVelocity.magnitude:0.00} m/s)");
            Report.AppendLine($"  info leap-death: died moving {deathVelocity.magnitude:0.0} m/s, corpse skidded {Vector3.Distance(Flat(deathPos), Flat(rb.worldCenterOfMass)):0.0} m");
        }
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

    static async Awaitable Crate()
    {
        Clear();
        MakePlayer(new Vector3(0, 0, 40));
        await Awaitable.NextFrameAsync();
        var crab = Spawn(HeadcrabType.Poison, Vector3.zero, 40);
        var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        crate.name = "fixture:crate"; crate.transform.localScale = Vector3.one * .45f;
        crate.transform.position = new Vector3(0, 2.4f, 0);
        crate.GetComponent<Renderer>().material.color = new Color(.55f, .4f, .25f);
        var crb = crate.AddComponent<Rigidbody>(); crb.mass = 40; crb.isKinematic = true;
        float hp0 = crab.CurrentHealth;
        using var shot = new Shot("crate");
        await Frames(shot, 180, i => (new Vector3(0, .25f, 0), new Vector3(1.7f, 1.0f, -1.3f)), crab, i => { if (i == 30) crb.isKinematic = false; });
        Report.AppendLine($"  info crate: crab health {hp0:0.#} -> {(crab ? crab.CurrentHealth : 0):0.#}, dead {(!crab || crab.IsDead)}");
    }


    static async void Run()
    {
        output = Path.GetFullPath("HeadcrabOutput");
        Directory.CreateDirectory(output);
        try
        {
            Time.captureFramerate = Fps;
            BuildWorld();
            string only = Environment.GetCommandLineArgs().SkipWhile(a => a != "-hcOnly").Skip(1).FirstOrDefault();
            if (only == "fast") { await Attack(HeadcrabType.Fast, "fast-attack", 240); goto done; }
            await Attack(HeadcrabType.Normal, "classic-attack", 270);
            await Attack(HeadcrabType.Fast, "fast-attack", 240);
            await Attack(HeadcrabType.Poison, "poison-attack", 330);
            await Attack(HeadcrabType.Baby, "baby-attack", 240);
            await Turn();
            await Drown();
            await Burrow();
            await LeapDeath();
            await Crate();
            done:;
        }
        catch (Exception e) { Failures.Add(e.ToString()); Debug.LogException(e); }
        string verdict = Failures.Count == 0 ? "PASS" : "FAIL\n" + string.Join("\n", Failures);
        File.WriteAllText(Path.Combine(output, "result.txt"), verdict + "\n\n" + Report);
        Debug.Log("headcrab live fixture:\n" + verdict + "\n" + Report);
        EditorApplication.Exit(Failures.Count == 0 ? 0 : 1);
    }
}
