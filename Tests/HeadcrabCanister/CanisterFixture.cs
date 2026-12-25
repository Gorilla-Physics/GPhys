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
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// the real canister dropping real headcrabs. shares its stage with the headcrab fixture.
public static partial class HeadcrabLiveFixture
{
    const string CanisterKey = "GPhys.CanisterTest";

    public static void BeginCanister()
    {
        HeadcrabAnimStates.Run();
        SessionState.SetBool(CanisterKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void ListenCanister() => EditorApplication.playModeStateChanged += state =>
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(CanisterKey, false)) return;
        SessionState.SetBool(CanisterKey, false);
        RunCanister();
    };

    static readonly List<Headcrab> Crabs = new();

    static HeadcrabCanister Drop(Vector3 at, HeadcrabType type, bool mine = true)
    {
        var go = Object.Instantiate(Load("HeadcrabCanOfBeans_P"), at, Quaternion.identity);
        go.name = "fixture:canister";
        var canister = go.AddComponent<HeadcrabCanister>();
        canister.headcrabType = type;
        canister.HasImpactAuthority = mine;
        if (!mine) canister.headcrabCount = 0;
        canister.impactPosition = at;
        canister.LaunchCanister();
        return canister;
    }

    static T Prop<T>(PrimitiveType shape, Vector3 at) where T : Component
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = "fixture:prop";
        go.transform.position = at;
        return go.AddComponent<T>();
    }

    static async Awaitable Strike(HeadcrabType type, string name)
    {
        Clear();
        Crabs.Clear();
        MakePlayer(new Vector3(0f, 0f, 8f));
        var npc = Prop<CanisterDummy>(PrimitiveType.Capsule, new Vector3(-6f, 1f, 0f));
        var under = Prop<CanisterDummy>(PrimitiveType.Capsule, new Vector3(0f, 1f, -1.5f));
        npc.maxHealth = under.maxHealth = 1000f;
        var box = Prop<Rigidbody>(PrimitiveType.Cube, new Vector3(5f, .5f, 1f));
        var theirs = Prop<Rigidbody>(PrimitiveType.Cube, new Vector3(5f, .5f, -3f));
        theirs.gameObject.AddComponent<NetworkedObject>().isMine = false;
        await Awaitable.NextFrameAsync();
        npc.CurrentHealth = under.CurrentHealth = 1000f;
        GTHealth.LastLaunch = Vector3.zero;

        var canister = Drop(Vector3.zero, type);
        float began = Time.time, landed = -1f, opened = -1f, half = 0f, fastest = 0f;
        var born = new List<float>();
        var walked = new HashSet<Headcrab>();
        var paths = new Dictionary<Headcrab, string>();
        canister.OnImpacted += () => landed = Time.time - began;
        canister.OnOpened += () => opened = Time.time - began;
        Check(!canister.GetComponent<Collider>().enabled, "nothing to bump into while it falls");
        using (var shot = new Shot(name))
        {
            for (int i = 0; i < 30 * 21; i++)
            {
                if (half == 0f && Time.time - began >= 2.5f) half = canister.transform.position.magnitude / (5f - (Time.time - began));
                while (born.Count < Crabs.Count) born.Add(Time.time - began);
                foreach (var crab in Crabs) // some leap off the lip and land on your head, so the floor is not the only way out.
                    if (crab && crab.transform.position.y > -.1f && crab.transform.position.magnitude > (crab.transform.position.y < .35f ? .5f : 1.2f)) walked.Add(crab);
                if (i % 8 == 0)
                    foreach (var crab in Crabs)
                        if (crab) paths[crab] = (paths.TryGetValue(crab, out var path) ? path : "") + crab.transform.position.ToString("F1");
                fastest = Mathf.Max(fastest, box.linearVelocity.magnitude);
                bool near = opened > 0f && Time.time - began > opened + 1f;
                if (i > 85) // the first three seconds are mostly sky.
                {
                    if (near) shot.Capture(new Vector3(0f, .5f, 0f), -canister.Direction * 2.6f + Vector3.up * .4f + Vector3.Cross(Vector3.up, canister.Direction).normalized * 3.4f);
                    else shot.Capture(new Vector3(0f, 3f, 0f), new Vector3(13f, 3f, 11f));
                }
                await Awaitable.NextFrameAsync();
            }
        }
        Report.AppendLine($"  info {name}: landed {landed:0.00} s, open {opened:0.00} s, crabs at {string.Join(", ", born.Select(b => b.ToString("0.0")))}");
        Check(Mathf.Abs(landed - 5f) < .1f && Mathf.Abs(half - 57f) < 1f, $"five seconds of falling at {half:0.0} m/s (3000 units)");
        Check(canister.transform.position == Vector3.zero && canister.GetComponent<Collider>().enabled, "it lands exactly where it was sent and is solid");
        Check(canister.transform.right.y > .5f, "nose down, hatch up");
        Check(born.Count == 6 && born[0] - opened is > 2.9f and < 3.2f && born.Zip(born.Skip(1), (a, b) => b - a).All(gap => gap is > .95f and < 2.1f), $"six crabs, the first three seconds after opening, then one every 1 to 2");
        Check(Crabs.All(c => c && c.headcrabType == type), "the right kind of crab");
        Check(Crabs.Take(5).All(walked.Contains) && Crabs.All(c => c && c.transform.position.y > -.1f), "they all get out: " + string.Join(" ", Crabs.Select(c => c ? c.transform.position.ToString("F1") : "gone")));
        foreach (var crab in Crabs.Take(5).Where(c => !walked.Contains(c))) Report.AppendLine("  path " + paths[crab]);
        float expect = 1000f - 150f; // six metres is outside the inner quarter
        Check(npc.CurrentHealth > expect && npc.CurrentHealth < 990f, $"splash hurts somebody 6 m away ({1000f - npc.CurrentHealth:0})");
        Check(under.CurrentHealth <= 850f, $"and the one underneath gets all of it ({1000f - under.CurrentHealth:0})");
        Check(fastest > 5f, $"boxes go flying ({fastest:0.0} m/s)");
        Check(theirs.position.z < -2.9f && theirs.linearVelocity.magnitude < .5f, "but not somebody elses");
        Check(GTHealth.LastLaunch.y > 0f, $"you get shoved {GTHealth.LastLaunch.magnitude:0.0} m/s");
    }

    static async Awaitable Rules()
    {
        Clear();
        Crabs.Clear();
        MakePlayer(new Vector3(0f, 0f, 8f));
        var npc = Prop<CanisterDummy>(PrimitiveType.Capsule, new Vector3(-3f, 1f, 0f));
        await Awaitable.NextFrameAsync();
        var theirs = Drop(Vector3.zero, HeadcrabType.Fast, false);
        var again = Drop(Vector3.zero, HeadcrabType.Fast, false);
        Check(theirs.Direction == again.Direction, "everyone sees it come from the same side");
        var other = Drop(new Vector3(400f, 0f, 90f), HeadcrabType.Fast, false);
        Check(theirs.Direction != other.Direction, "but not every canister does");
        Object.Destroy(again.gameObject);
        Object.Destroy(other.gameObject);
        for (int i = 0; i < 30 * 12; i++) await Awaitable.NextFrameAsync();
        Check(npc.CurrentHealth == npc.maxHealth && Crabs.Count == 0, "somebody elses canister hurts no npcs here and brings no crabs");
        Check(Mathf.Abs(100f - GTHealth.Instance.currentHealth - 51f) < 5f, $"it does hurt you: {100f - GTHealth.Instance.currentHealth:0} at 8 m (valve's curve says 51)");
        Clear();
        MakePlayer(new Vector3(0f, 0f, 14.9f));
        await Awaitable.NextFrameAsync();
        Drop(Vector3.zero, HeadcrabType.Fast, false);
        for (int i = 0; i < 170; i++) await Awaitable.NextFrameAsync();
        Check(GTHealth.Instance.currentHealth == 100f, "15 m away is far enough");
    }

    static async void RunCanister()
    {
        output = Path.GetFullPath("CanisterOutput");
        Directory.CreateDirectory(output);
        try
        {
            Time.captureFramerate = Fps;
            BuildWorld();
            CombineTurrets.Smoke = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BundledAssets/GPhys/Icons/sprites/smoke_trail.png");
            CombineTurrets.Particle = AssetDatabase.LoadAssetAtPath<Material>("Assets/BundledAssets/GPhys/Models/gunship/Effects/Materials/particle_smokegrenade.mat");
            GPhys.Plugin.Instance.MakeHeadcrab = (at, turn, type, crawl) =>
            {
                var crab = Spawn(type, at, 0f);
                crab.transform.rotation = turn;
                crab.WillCrawlFromCanisterWhenSpawned = crawl;
                Crabs.Add(crab);
                return crab;
            };
            string only = Environment.GetCommandLineArgs().SkipWhile(a => a != "-takes").Skip(1).FirstOrDefault() ?? "rules,classic,fast,poison";
            foreach (string take in only.Split(','))
            {
                if (take == "rules") await Rules();
                else await Strike(take == "fast" ? HeadcrabType.Fast : take == "poison" ? HeadcrabType.Poison : HeadcrabType.Normal, take);
            }
        }
        catch (Exception e) { Failures.Add(e.ToString()); Debug.LogException(e); }
        File.WriteAllText(Path.Combine(output, "result.txt"), (Failures.Count == 0 ? "PASS" : "FAIL\n" + string.Join("\n", Failures)) + "\n\n" + Report);
        EditorApplication.Exit(Failures.Count == 0 ? 0 : 1);
    }
}
