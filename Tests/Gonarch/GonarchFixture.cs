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
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using GorillaLocomotion;
using GPhys;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Maps;
using GPhys.Types.Objects;
using GPhys.Types.Studio;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

// films the real Gonarch.cs: the addon's brain and her feet on flat, sloped, stepped and broken ground.
public static class GonarchFixture
{
    const string Key = "GPhys.TestGonarch";
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    static string OutputRoot => Path.GetFullPath("GonarchOutput");
    static readonly List<string> Done = new List<string>(), Failed = new List<string>();
    static readonly List<GameObject> Owned = new List<GameObject>();
    static Transform player, eye;
    static Material grid;
    static NavMeshDataInstance nav;
    static Gonarch gonarch;

    static void Check(bool valid, string what) => (valid ? Done : Failed).Add(what);

    static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }

    public static void Begin()
    {
        try
        {
            Directory.CreateDirectory(OutputRoot);
            var assets = Directory.GetFiles("Assets/BundledAssets", "*", SearchOption.AllDirectories)
                .Select(p => p.Replace('\\', '/')).Where(p => !p.EndsWith(".meta") && !p.EndsWith(".hlsl") && !p.EndsWith(".cs") && !p.Contains("/Renderer/") && !p.Contains("/Shaders/")).ToArray();
            var manifest = BuildPipeline.BuildAssetBundles(OutputRoot, new[] { new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets } },
                BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
            Require(manifest, "The fixture bundle did not build.");
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception failure)
        {
            Debug.LogException(failure);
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

    static GameObject Block(Vector3 centre, Vector3 size, Quaternion? turn = null, Color? tint = null)
    {
        var block = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
        block.transform.SetPositionAndRotation(centre, turn ?? Quaternion.identity);
        block.transform.localScale = size;
        var renderer = block.GetComponent<Renderer>();
        renderer.material = new Material(grid) { mainTextureScale = new Vector2(size.x / 2f, size.z / 2f) };
        renderer.material.color = tint ?? new Color(.62f, .62f, .6f);
        return block;
    }

    static GameObject Floor(float size = 160f) => Block(new Vector3(0f, -.5f, 0f), new Vector3(size, 1f, size));

    static void BakeNav()
    {
        Physics.SyncTransforms();
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(new Bounds(Vector3.zero, Vector3.one * 200f), ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
        nav = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), sources, new Bounds(Vector3.zero, Vector3.one * 200f), Vector3.zero, Quaternion.identity));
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

        foreach (var (turn, power, shadows) in new[] { (Quaternion.Euler(50f, -35f, 0f), 1.5f, LightShadows.Soft), (Quaternion.Euler(25f, 140f, 0f), .55f, LightShadows.None) })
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
        var body = root.GetComponent<CapsuleCollider>();
        var head = new GameObject("head").transform;
        head.SetParent(root.transform, false);
        head.localPosition = Vector3.up * .8f;
        var headCollider = head.gameObject.AddComponent<SphereCollider>();
        headCollider.radius = .1f;
        var rigid = root.AddComponent<Rigidbody>();
        rigid.isKinematic = true;
        player = root.transform;
        var tagger = root.AddComponent<GorillaTagger>();
        tagger.bodyCollider = body;
        tagger.headCollider = headCollider;
        tagger.rigidbody = rigid;
        GorillaTagger.Instance = tagger;
        GTPlayer.Instance.transform = player;
        GTPlayer.Instance.headCollider = headCollider;
        GTPlayer.Instance.bodyCollider = body;
        GTPlayer.Instance.playerRigidBody = rigid;
        GTHealth.Instance = root.AddComponent<GTHealth>();
        HEVSuit.Instance = root.AddComponent<HEVSuit>();
        root.AddComponent<AudioListener>();
        ControllerInputPoller.instance = new ControllerInputPoller();
    }

    static void PutPlayer(float x, float z, float y = 0f)
    {
        player.position = new Vector3(x, y + .75f, z);
        GTHealth.Instance.currentHealth = 1000f;
        Physics.SyncTransforms();
    }

    static async Task Cut()
    {
        foreach (var go in Owned) if (go) Object.Destroy(go);
        Owned.Clear();
        foreach (var go in Plugin.Instance.createdObjects) if (go) Object.Destroy(go);
        Plugin.Instance.createdObjects.Clear();
        foreach (var spit in Object.FindObjectsByType<Gonarch.GonarchSpit>(FindObjectsSortMode.None)) Object.Destroy(spit.gameObject);
        foreach (var piece in Pieces) Object.Destroy(piece.gameObject);
        foreach (var card in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (card.name.StartsWith("decal card")) Object.Destroy(card.gameObject);
        nav.Remove();
        PutPlayer(0f, -500f);
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
        UnityEngine.Random.InitState(7);
    }

    static async Task Spawn(Vector3 at, float yaw = 0f)
    {
        var go = Track(Object.Instantiate(Plugin.Instance.LoadAsset<GameObject>("Gonarch_P"), at, Quaternion.Euler(0f, yaw, 0f)));
        gonarch = go.AddComponent<Gonarch>();
        for (int i = 0; i < 30 && !gonarch.Rig; i++) await Awaitable.NextFrameAsync();
        Require(gonarch.Rig && gonarch.animator, "Gonarch built no body.");
    }

    static Rigidbody[] Pieces => Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Where(r => r.name.StartsWith("Gonarch_") && !r.GetComponent<Gonarch>()).ToArray();

    static int Decals(string picture) => Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r => r.name.StartsWith("decal card") && r.name.Contains(picture));

    static object Call(string name, params object[] args) => typeof(Gonarch).GetMethod(name, Any).Invoke(gonarch, args);
    static FieldInfo Field(string name)
    {
        for (var type = typeof(Gonarch); type != null; type = type.BaseType)
            if (type.GetField(name, Any) is { } field) return field;
        throw new MissingFieldException(name);
    }

    static float Health
    {
        get => (float)typeof(GNPC).GetProperty("currentHealth", Any).GetValue(gonarch);
        set => typeof(GNPC).GetProperty("currentHealth", Any).SetValue(gonarch, value);
    }

    static void Set(string field, object value) => Field(field).SetValue(gonarch, value);
    static T Get<T>(string field) => (T)Field(field).GetValue(gonarch);

    static readonly string[] Only = (Environment.GetEnvironmentVariable("GONARCH_CLIPS") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
    static bool Wanted(string clip) => Only.Length == 0 || Only.Contains(clip);

    static async Task Frame(NpcClip clip, Vector3 camera, Vector3 look, string text, string still = null)
    {
        bool shot = false;
        // the sprites turn to the main camera, so it stands where the picture is taken.
        eye.SetPositionAndRotation(camera, Quaternion.LookRotation(look - camera));
        FixtureLateFrame.Next = () =>
        {
            clip.Capture(camera, look, text, still);
            shot = true;
        };
        for (int i = 0; i < 3 && !shot; i++) await Awaitable.NextFrameAsync();
        Require(shot, "A frame was not drawn.");
    }

    static string Now => gonarch.GetCurrentState() + "  /  " + (gonarch.animator.Current?.name ?? "-");

    // offset is off her middle, and the camera only pans, so sliding feet show up against the floor.
    static async Task Roll(NpcClip clip, float seconds, Vector3 offset, string title, Func<int, string> still = null, Func<bool> stop = null, Action tick = null, bool both = false)
    {
        int frames = Mathf.RoundToInt(seconds * 20f);
        for (int i = 0; i < frames; i++)
        {
            if (stop != null && stop()) return;
            tick?.Invoke();
            Vector3 look = gonarch.transform.position + Vector3.up * 1.7f;
            if (both) look = Vector3.Lerp(look, player.position, .45f);
            await Frame(clip, look + offset, look, "Gonarch  /  " + title + "  /  " + Now, still?.Invoke(i));
        }
    }

    static Func<int, string> At(params (int frame, string name)[] shots) => i => shots.FirstOrDefault(s => s.frame == i).name;

    sealed class FeetLog
    {
        readonly Transform[] feet;
        readonly int[] chains;
        readonly float[] rest;
        readonly Vector3?[] last;
        readonly List<float> gaps = new List<float>(), slips = new List<float>();

        public FeetLog(float[] rest)
        {
            var library = gonarch.animator.Library;
            chains = Enumerable.Range(0, library.IKChains.Length).Where(c => library.IKChains[c].name.EndsWith("foot", StringComparison.OrdinalIgnoreCase)).ToArray();
            feet = chains.Select(c => gonarch.Rig.Bone(library.Bones[library.IKChains[c].links[2]].name)).ToArray();
            this.rest = rest ?? new float[feet.Length];
            last = new Vector3?[feet.Length];
        }

        public int Count => feet.Length;
        public float[] Heights() => feet.Select(f => f.position.y - gonarch.transform.position.y).ToArray();

        static float Ground(Vector3 at)
        {
            foreach (var hit in Physics.RaycastAll(at + Vector3.up * 3f, Vector3.down, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!hit.collider.GetComponentInParent<GNPC>() && !hit.transform.IsChildOf(player)) return hit.point.y;
            return float.NaN;
        }

        public void Sample()
        {
            var animator = gonarch.animator;
            var sequence = animator.Current;
            int[] anims = new int[4];
            float[] weights = new float[4];
            animator.Library.SeqAnims(sequence, animator.PoseParameters, anims, weights);
            var rules = animator.Library.Anims[anims[Array.IndexOf(weights, weights.Max())]].ikRules;
            bool still = animator.GroundSpeed() < .01f;
            for (int i = 0; i < feet.Length; i++)
            {
                var mine = rules.Where(r => r.chain == chains[i] && r.type == 3).ToArray();
                float planted = mine.Length == 0 ? still ? 1f : 0f : mine.Max(r => animator.IKRuleWeight(r, animator.Cycle));
                float ground = Ground(feet[i].position);
                if (planted < .999f || float.IsNaN(ground)) { last[i] = null; continue; }
                gaps.Add(Mathf.Abs(feet[i].position.y - ground - rest[i]));
                if (last[i] is { } was) slips.Add(Vector2.Distance(new Vector2(was.x, was.z), new Vector2(feet[i].position.x, feet[i].position.z)));
                last[i] = feet[i].position;
            }
        }

        public float MeanGap => gaps.Count == 0 ? float.NaN : gaps.Average();
        public float WorstGap => gaps.Count == 0 ? float.NaN : gaps.OrderBy(g => g).ElementAt((int)(gaps.Count * .95f));
        public float MeanSlip => slips.Count == 0 ? float.NaN : slips.Average() * 20f;
        public string Text => $"{gaps.Count} planted samples, foot off the ground by {MeanGap * 100f:F1} cm on average, {WorstGap * 100f:F1} cm at the 95th percentile, sliding {MeanSlip * 100f:F1} cm/s";
    }

    static float[] flatRest;

    // walks her the way possession does, so nothing but the ground changes between takes.
    static async Task<FeetLog> March(string name, string title, float speed, float seconds, Vector3 offset, bool ik, params (int, string)[] stills)
    {
        gonarch.isBeingMindControlled = true;
        gonarch.animator.FootIK = ik;
        typeof(Gonarch).GetMethod("PossessedGroundSpeed", Any).Invoke(gonarch, new object[] { 0f, speed > 5f });
        var log = new FeetLog(flatRest);
        using var clip = new NpcClip(OutputRoot, name);
        await Roll(clip, seconds, offset, title + (ik ? "" : "  /  foot IK OFF"), At(stills), null, () =>
        {
            gonarch.transform.position += Vector3.forward * (speed * Time.deltaTime);
            Call("UpdatePossessedMotion", new Vector3(0f, 0f, speed));
            log.Sample();
        });
        return log;
    }

    static async void Record()
    {
        int exit = 1;
        void Watch(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) Failed.Add("unity logged: " + message + " " + stack.Split('\n').FirstOrDefault(l => l.Contains("Gonarch")));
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
            await LoadEffects();
            var shots = new (string name, Func<Task> film)[]
            {
                ("gallery", Gallery), ("effects", Effects), ("wander", WanderAbout), ("chase-melee", ChaseMelee), ("melee-all", MeleeAll), ("solid", Solid), ("volleys", Volleys), ("charge", Charge), ("birth", Birth),
                ("second-phase", SecondPhase), ("armour", Armour),
                ("obstacle", Obstacle), ("gaps", Gaps), ("crowd", Crowd), ("no-navmesh", NoNavMesh), ("fight-npcs", FightNpcs), ("possession", Possession), ("death", Death),
                ("ik-idle", IkIdle), ("ik-flat", IkFlat), ("ik-slope", IkSlope), ("ik-steps", IkSteps), ("ik-rubble", IkRubble),
            };
            await MeasureRest();
            foreach (var (name, film) in shots)
            {
                if (!Wanted(name)) continue;
                try { await film(); }
                catch (Exception failure) { Failed.Add(name + " broke: " + (failure.InnerException ?? failure)); }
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

    static readonly string[] Systems = { "gonarch_local", "gonarch_spit_explode", "mortar_acid_trail", "mortar_acid_all", "mortar_explosion_all", "gonarch_shockwave_all", "gonarch_footstep", "blood_trail_gib_gonarch",
        "gonarch_intro_dustcloud", "gonarch_muzzleflash", "gonarch_ballspit", "gonarch_bebcrab_spawn" };

    static async Task LoadEffects()
    {
        var watcher = new GameObject("eye", typeof(Camera)) { tag = "MainCamera" };
        watcher.GetComponent<Camera>().cullingMask = 0;
        eye = watcher.transform;
        SourceEffects.Install(File.ReadAllBytes("SourceParticles.bytes"), Systems);
        for (float until = Time.realtimeSinceStartup + 30f; !SourceEffects.Ready && Time.realtimeSinceStartup < until;) await Awaitable.NextFrameAsync();
        Require(SourceEffects.Ready, "The particle pack was never read.");
        foreach (string name in Systems) Check(SourceEffects.Has(name), "particle system " + name + " is in the pack");
        foreach (string name in new[] { "gonarch_slime", "goo/goo3", "antlion_goop3/antlion_goop3_trail2", "fireball_green", "disease/disease_bubble_1", "bm_whispysmoke_001", "spray1/spray1", "smoke1/smoke3" })
            Check(SourceEffects.Store.Look("particle/" + name)?.Material, "particle material " + name + " loads");
    }

    // one of everything that comes out of her, up close and slow enough to look at.
    static async Task Effects()
    {
        await Cut();
        Floor();
        await Spawn(new Vector3(0f, 0f, -30f));
        gonarch.disableThinking = true;
        using var clip = new NpcClip(OutputRoot, "effects");
        foreach (var (kind, far) in new[] { (Gonarch.SpitKind.Spit, 5f), (Gonarch.SpitKind.Bomb, 11f), (Gonarch.SpitKind.Acid, 7f) })
        {
            Vector3 from = new Vector3(0f, 3f, -4f);
            var ball = Gonarch.GonarchSpit.Launch(gonarch, kind, from, new Vector3(0f, 5f, 4f), false);
            int landed = -1;
            Vector3 last = from;
            string name = "fx-" + kind.ToString().ToLowerInvariant();
            for (int i = 0; i < 110; i++)
            {
                if (ball) last = ball.transform.position;
                if (landed < 0 && (!ball || ball.Landed)) landed = i;
                Vector3 look = landed >= 0 ? last + Vector3.up * .8f : last;
                float back = landed >= 0 ? far : 4f;
                await Frame(clip, look + new Vector3(-.85f, .35f, -.4f).normalized * back, look, "Gonarch  /  effects, " + kind,
                    i == 14 ? name + "-air" : landed > 0 && i == landed + 4 ? name + "-land" : landed > 0 && i == landed + 25 ? name + "-after" : landed > 0 && i == landed + 44 ? name + "-late" : null);
            }
            Check(landed > 0, kind + " lands after " + landed * .05f + " s");
            Check(!ball, kind + " cleans itself up");
        }
        foreach (string name in new[] { "gonarch_shockwave_all", "gonarch_footstep", "gonarch_intro_dustcloud", "gonarch_ballspit", "gonarch_bebcrab_spawn", "gonarch_muzzleflash" })
        {
            var effect = SourceEffects.Play(name, new Vector3(0f, .1f, 0f), Quaternion.identity);
            Check(effect != null, name + " plays");
            Vector3 look = Vector3.up;
            for (int i = 0; i < 30; i++) await Frame(clip, new Vector3(-7f, 3.5f, -6f), look, "Gonarch  /  effects, " + name, i == 6 ? "fx-" + name.Replace("gonarch_", "") : null);
            effect?.Remove();
        }
    }

    static async Task MeasureRest()
    {
        await Cut();
        Floor();
        await Spawn(Vector3.zero);
        gonarch.disableThinking = true;
        gonarch.animator.FootIK = false;
        var probe = new StringBuilder("standing up: ");
        for (int i = 0; i < 20; i++)
        {
            await Awaitable.NextFrameAsync();
            if (i % 4 == 0) probe.Append($"y {gonarch.transform.position.y:F3} grounded {gonarch.Grounded} model {gonarch.Rig.transform.position.y:F3}; ");
        }
        object[] support = { 0f };
        bool under = (bool)Call("FindSupport", support);
        probe.Append($"support {under} {support[0]}; ");
        foreach (var c in Physics.OverlapBox(gonarch.transform.position + Vector3.up * 1.9f, Vector3.one * 2.2f)) probe.Append(c.name + " " + c.bounds.min.y.ToString("F2") + ".." + c.bounds.max.y.ToString("F2") + ", ");
        Done.Add(probe.ToString());
        flatRest = new FeetLog(null).Heights();
        Check(flatRest.Length == 4, "four feet have IK chains, resting at " + string.Join(", ", flatRest.Select(h => h.ToString("F3"))) + " m");
        var bounds = gonarch.Rig.Renderers[0].bounds;
        foreach (var renderer in gonarch.Rig.Renderers)
        {
            var baked = new Mesh();
            renderer.BakeMesh(baked, true);
            var points = baked.vertices.Select(renderer.transform.TransformPoint).ToArray();
            var real = GeometryUtility.CalculateBounds(points, Matrix4x4.identity);
            if (renderer == gonarch.Rig.Renderers[0]) bounds = real; else bounds.Encapsulate(real);
        }
        Check(bounds.min.y > -.25f && bounds.min.y < .15f, $"she stands on the floor (lowest point {bounds.min.y:F2} m) and measures {bounds.size.x:F2} x {bounds.size.y:F2} x {bounds.size.z:F2} m");
        Check(gonarch.Rig.Renderers.All(r => r.sharedMaterial.shader.name == StudioFace.BodyShaderName), "every mesh uses " + StudioFace.BodyShaderName);
        foreach (string field in new[] { "FootstepSounds", "ChargeSteps", "SackSounds", "DeathSounds", "AttackSounds", "AttackHitSounds", "AttackMissSounds", "BirthSounds", "AlertSounds", "PainSounds", "ChatSounds", "MoanSounds", "BreathSounds", "TauntSounds" })
            Check(((AudioClip[])typeof(Gonarch).GetProperty(field, Any).GetValue(null)).All(c => c), "every clip in " + field + " loads");
        foreach (string clip in new[] { "gonarch_roar_sing1", "gonarch_thump1", "gonarch_explode", "gonarch_bomb_explode", "gonarch_fumer", "gonarch_mortar1", "gonarch_acid_splat", "gonarch_acid_idle", "gonarch_music" })
            Check(GSounds.Get(clip), "sound " + clip + " loads");
        Check(StudioAssets.Material("gonarch_gonarch_dmg1_d"), "her damaged skin loads");
    }

    static readonly string[] Shown = { "idle", "walk", "run", "MeleeStab1", "MeleeStab2", "SACK_WHACK_ATTACK", "Shockwave", "web_slash", "BallSpit", "BallSpit_3x", "MortarSpit", "MortarSpit_Rapid", "BebcrabSpawn",
        "Taunt", "Taunt_OnDeath_Laugh", "Taunt_Quick", "idletoCharge", "charge", "ChargeStop", "ChargeCancel", "ChargeCrash_Long_quick", "PhysHit_FL", "physShove", "c4a2a_injured", "death", "death_gas" };

    static async Task Gallery()
    {
        await Cut();
        Floor();
        await Spawn(Vector3.zero, 150f);
        gonarch.disableThinking = true;
        int played = 0;
        using var clip = new NpcClip(OutputRoot, "gallery");
        foreach (string name in Shown)
        {
            if (!gonarch.animator.SetSequence(name, true)) { Failed.Add("Sequence " + name + " is missing."); continue; }
            played++;
            float length = Mathf.Min(gonarch.animator.SequenceDuration(), 2.4f);
            await Roll(clip, length, new Vector3(-4.5f, 2.6f, -9f), "her animations", At((Mathf.RoundToInt(length * 11f), "anim-" + name.ToLowerInvariant())));
        }
        Check(played == Shown.Length, played + " of " + Shown.Length + " fight animations play");
        int all = gonarch.animator.Library.Sequences.Count(s => gonarch.animator.SetSequence(s.name, true));
        Check(all == 107, all + " sequences can be started");
    }

    static async Task WanderAbout()
    {
        await Cut();
        Floor();
        BakeNav();
        await Spawn(Vector3.zero);
        Vector3 from = gonarch.transform.position;
        float top = 0f;
        bool walked = false;
        using var clip = new NpcClip(OutputRoot, "wander");
        await Roll(clip, 24f, new Vector3(-6f, 4f, -9f), "nobody about", i => i == 20 ? "wander-idle" : walked && top < 90f && (top = 99f) > 0f ? "wander-walk" : null, null, () =>
        {
            Vector3 v = gonarch.Velocity;
            v.y = 0f;
            if (top < 90f) top = Mathf.Max(top, v.magnitude);
            walked |= v.magnitude > 1f && gonarch.animator.Current.name == "walk";
        });
        Check(walked && Vector3.Distance(from, gonarch.transform.position) > 1f, "with nobody about she idles, then wanders off at a walk");
    }

    static void NoSpecials()
    {
        foreach (string timer in new[] { "nextBirth", "nextTaunt", "nextCharge", "nextRange", "nextBarrage" }) Set(timer, Time.time + 999f);
    }

    static async Task ChaseMelee()
    {
        await Cut();
        Floor();
        BakeNav();
        await Spawn(Vector3.zero);
        PutPlayer(0f, 30f);
        NoSpecials();
        float health = 1000f, top = 0f;
        var taken = new List<float>();
        bool shotChase = false, shotHit = false;
        using var clip = new NpcClip(OutputRoot, "chase-melee");
        await Roll(clip, 13f, new Vector3(-10f, 4.5f, -5f), "chase and melee", i =>
        {
            if (i == 6) return "ai-alert";
            if (!shotChase && gonarch.Doing == "Chase" && top > 5f) { shotChase = true; return "ai-chase"; }
            if (!shotHit && taken.Count > 0) { shotHit = true; return "ai-melee"; }
            return null;
        }, null, () =>
        {
            if (gonarch.Doing == "Chase")
            {
                Vector3 v = gonarch.Velocity;
                v.y = 0f;
                top = Mathf.Max(top, v.magnitude);
                if (player.position.z < 60f) player.position += Vector3.forward * (4f * .05f);
            }
            if (GTHealth.Instance.currentHealth < health) taken.Add(health - GTHealth.Instance.currentHealth);
            health = GTHealth.Instance.currentHealth;
        });
        Check(top > 11f && top < 11.8f, $"she runs at {top:F2} m/s (addon: 603 units, 11.46)");
        Check(taken.Count > 0 && taken.All(d => d >= 30f && d <= 70f), $"melee landed {taken.Count} times for {string.Join(", ", taken.Select(d => d.ToString("F0")))} (addon: 30-38 or 60-70)");
    }

    // each of her three swings, once with somebody there and once with nobody.
    static async Task MeleeAll()
    {
        using var clip = new NpcClip(OutputRoot, "melee-all");
        foreach (var (which, name, low, high, at) in new[] { (0, "stab", 30f, 38f, .4f), (1, "shockwave", 60f, 70f, 1.6f), (2, "slash", 30f, 38f, 1.3f) })
            foreach (bool there in new[] { true, false })
            {
                await Cut();
                Floor();
                await Spawn(Vector3.zero);
                gonarch.disableThinking = true;
                PutPlayer(0f, there ? 4f : 60f);
                typeof(Gonarch).GetMethod("StartMelee", Any, null, new[] { typeof(int) }, null).Invoke(gonarch, new object[] { which });
                float began = Time.time, landed = -1f;
                await Roll(clip, 2.4f, new Vector3(-9f, 4f, 1f), "melee, " + name + (there ? "" : ", nobody there"), i => there && landed >= 0f && landed < 90f && (landed += 100f) > 0f ? "ai-melee-" + name : null, null,
                    () => { if (landed < 0f && GTHealth.Instance.currentHealth < 1000f) landed = Time.time - began; });
                if (landed > 90f) landed -= 100f;
                float hurt = 1000f - GTHealth.Instance.currentHealth;
                if (there) Check(hurt >= low && hurt <= high && Mathf.Abs(landed - at) < .12f, $"{name} does {hurt:F0} at {landed:F2} s (addon: {low}-{high} at {at})");
                else Check(hurt == 0f, name + " misses somebody out of reach");
            }
    }

    // every attack that carries her forward, with somebody right there.
    static async Task Solid()
    {
        await Cut();
        Floor();
        BakeNav();
        float close = 99f;
        using var clip = new NpcClip(OutputRoot, "solid");
        foreach (float z in new[] { 3f, 12f })
        {
            await Spawn(Vector3.zero);
            PutPlayer(0f, z);
            NoSpecials();
            await Roll(clip, 9f, new Vector3(-9f, 4f, -4f), "nobody ends up under her", At((60, "ai-solid-" + z)), null, () =>
            {
                GTHealth.Instance.currentHealth = 1000f;
                close = Mathf.Min(close, Vector2.Distance(new Vector2(player.position.x, player.position.z), new Vector2(gonarch.transform.position.x, gonarch.transform.position.z)));
            });
            Object.Destroy(gonarch.gameObject);
        }
        Check(close > 1.1f, $"she never walks over the player, {close:F2} m from her middle at the closest");
    }

    static async Task Volleys()
    {
        using var clip = new NpcClip(OutputRoot, "volleys");
        foreach (var (which, name, balls) in new[] { (0, "BallSpit", 4), (1, "BallSpit_3x", 9), (2, "MortarSpit", 5), (3, "MortarSpit_Rapid", 9) })
        {
            await Cut();
            Floor();
            await Spawn(Vector3.zero);
            gonarch.disableThinking = true;
            PutPlayer(0f, 20f);
            Set("enemy", player);
            typeof(Gonarch).GetMethod("StartRange", Any, null, new[] { typeof(int) }, null).Invoke(gonarch, new object[] { which });
            var seen = new HashSet<Gonarch.GonarchSpit>();
            var last = new Dictionary<Gonarch.GonarchSpit, Vector3>();
            string low = name.ToLowerInvariant();
            await Roll(clip, 7f, new Vector3(-17f, 6f, -3f), "volley, " + name, i => i == 38 ? "ai-" + low : i == 66 ? "ai-" + low + "-land" : null, null, () =>
            {
                foreach (var ball in Object.FindObjectsByType<Gonarch.GonarchSpit>(FindObjectsSortMode.None)) { seen.Add(ball); last[ball] = ball.transform.position; }
            }, true);
            var off = last.Values.Select(v => Vector2.Distance(new Vector2(v.x, v.z), new Vector2(0f, 20f))).ToArray();
            Check(seen.Count == balls, $"{name} throws {seen.Count} (addon: {balls}), landing {off.Min():F1} to {off.Max():F1} m from the player, who lost {1000f - GTHealth.Instance.currentHealth:F0}");
        }
    }

    static async Task Charge()
    {
        await Cut();
        Floor();
        BakeNav();
        await Spawn(Vector3.zero);
        PutPlayer(0f, 24f);
        NoSpecials();
        Set("nextCharge", 0f);
        float top = 0f, hurt = 0f;
        bool shot = false, shotHit = false, went = false;
        using var clip = new NpcClip(OutputRoot, "charge");
        await Roll(clip, 9f, new Vector3(-15f, 6f, -2f), "charge", i =>
        {
            if (i == 40) return "ai-charge-windup";
            if (!shot && top > 15f) { shot = true; return "ai-charge"; }
            if (!shotHit && hurt > 0f) { shotHit = true; return "ai-charge-hit"; }
            return null;
        }, () => went && gonarch.Doing != "Charge", () =>
        {
            Vector3 v = gonarch.Velocity;
            v.y = 0f;
            if (Get<bool>("charging")) { went = true; top = Mathf.Max(top, v.magnitude); }
            if (hurt == 0f) hurt = 1000f - GTHealth.Instance.currentHealth;
        }, true);
        Check(went && top > 17f && top < 25f, $"she charges at {top:F1} m/s (clip: about 21)");
        Check(hurt >= 70f && hurt <= 80f, $"the charge does {hurt:F0} (addon: 70-80)");
        Check(gonarch.Doing != "Charge", "and she gets her brain back afterwards");
    }

    static async Task Birth()
    {
        await Cut();
        Floor();
        BakeNav();
        await Spawn(Vector3.zero, 0f);
        PutPlayer(0f, 14f);
        NoSpecials();
        Set("nextTaunt", 0f);
        Set("nextBirth", 0f);
        int most = 0;
        bool taunted = false, tauntFirst = false, shot = false, shotOut = false;
        using var clip = new NpcClip(OutputRoot, "birth");
        await Roll(clip, 11f, new Vector3(-7.5f, 2.8f, -6f), "taunt, then babies", i =>
        {
            if (i == 24) return "ai-taunt";
            if (!shot && gonarch.Doing == "Birth" && gonarch.animator.Cycle > .25f) { shot = true; return "ai-birth"; }
            if (!shotOut && gonarch.Babies >= 4 && gonarch.Doing != "Birth") { shotOut = true; return "ai-babies"; }
            return null;
        }, null, () =>
        {
            if (gonarch.Doing == "Taunt") taunted = true;
            if (gonarch.Doing == "Birth" && most == 0) tauntFirst = taunted;
            most = Mathf.Max(most, gonarch.Babies);
        });
        Check(tauntFirst, "she taunts before her first babies");
        Check(most == 4, "one birth gives " + most + " baby headcrabs (addon: 4)");
        foreach (var baby in gonarch.childrenGonarch.ToArray()) if (baby) baby.TakeDamage(500f, GTHealth.DamageType.Bullet);
        await Roll(clip, 1.5f, new Vector3(-7f, 2.6f, -5f), "babies shot");
        Check(gonarch.Babies == 0, "her count drops to " + gonarch.Babies + " when they die");
    }

    static async Task SecondPhase()
    {
        await Cut();
        Floor();
        BakeNav();
        await Spawn(Vector3.zero);
        PutPlayer(0f, 22f);
        NoSpecials();
        Check(Mathf.Approximately(gonarch.maxHealth, 14000f), "she has " + gonarch.maxHealth + " health (addon: 14000)");
        using var clip = new NpcClip(OutputRoot, "second-phase");
        var offset = new Vector3(-13f, 6f, -5f);
        await Roll(clip, .5f, offset, "second phase", At((8, "phase1-look")), null, null, true);
        Health = 7900f;
        float down = -1f, up = -1f, began = Time.time, healthDown = 0f;
        bool again = false;
        var pools = new HashSet<Gonarch.GonarchSpit>();
        Set("nextBarrage", 0f);
        await Roll(clip, 17f, offset, "second phase", i => i == 60 ? "phase2-down" : i == 215 ? "phase2-barrage" : i == 275 ? "phase2-pools" : null, null, () =>
        {
            if (gonarch.Doing == "Hurt" && down < 0f) down = Time.time - began;
            if (down >= 0f && healthDown == 0f && Time.time - began > 3f)
            {
                gonarch.TakeDamage(500f, GTHealth.DamageType.Bullet, gonarch.transform.position + Vector3.up, Vector3.up);
                healthDown = Health;
            }
            GTHealth.Instance.currentHealth = 1000f;
            if (up >= 0f && gonarch.Doing == "Hurt") again = true;
            if (up < 0f && Get<bool>("barrages")) up = Time.time - began;
            foreach (var ball in Object.FindObjectsByType<Gonarch.GonarchSpit>(FindObjectsSortMode.None)) if (ball.Kind == Gonarch.SpitKind.Acid) pools.Add(ball);
        }, true);
        Check(down >= 0f && Mathf.Abs(up - down - 7f) < .4f, $"under 8000 she goes down for {up - down:F1} s (addon: 7)");
        Check(!again, "and she only goes down once");
        Check(Mathf.Approximately(healthDown, 7900f), "nothing hurts her while she is down, health stays " + healthDown);
        Check(gonarch.Rig.Renderers.All(r => r.sharedMaterial.name.StartsWith("gonarch_gonarch_dmg1")), "she gets up wearing her damaged skin");
        Check(pools.Count == 24, "a barrage is " + pools.Count + " acid pools (addon: 12 pairs)");
    }

    static async Task Armour()
    {
        await Cut();
        Floor();
        await Spawn(Vector3.zero);
        gonarch.disableThinking = true;
        await Awaitable.NextFrameAsync();
        var boxes = gonarch.Rig.Face.Hitboxes;
        float Shot(int group)
        {
            var box = boxes.First(h => h.group == group);
            Vector3 at = gonarch.Rig.Bones[box.bone].TransformPoint((box.min + box.max) * .5f);
            float before = Health;
            gonarch.TakeDamage(100f, GTHealth.DamageType.Bullet, at, Vector3.up);
            return before - Health;
        }
        float shell = Shot(4097), sack = Shot(2), leg = Shot(4099);
        Check(Mathf.Abs(shell - 23f) < .1f && Mathf.Abs(sack - 100f) < .1f, $"100 damage does {shell:F0} to the shell, {sack:F0} to the sack and {leg:F0} to a leg (addon: 23, 100, 100)");
        float was = Health;
        gonarch.TakeDamage(100f, GTHealth.DamageType.Acid, gonarch.transform.position, Vector3.up);
        Check(Health == was, "acid does nothing to her");
        Check(gonarch.GetComponentsInChildren<BoxCollider>().Count(c => c.name == "hitbox") == boxes.Length, boxes.Length + " hitboxes hang off her bones");
        using var clip = new NpcClip(OutputRoot, "armour");
        // shows where a bullet can land.
        foreach (var box in boxes)
        {
            var cage = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(cage.GetComponent<Collider>());
            cage.transform.SetParent(gonarch.Rig.Bones[box.bone], false);
            cage.transform.localPosition = (box.min + box.max) * .5f;
            cage.transform.localScale = box.max - box.min;
            var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
            material.SetColor("_BaseColor", box.group == 4097 ? new Color(1f, .3f, .1f, .35f) : box.group == 2 ? new Color(1f, .9f, .2f, .35f) : new Color(.2f, .7f, 1f, .35f));
            cage.GetComponent<Renderer>().material = material;
        }
        await Roll(clip, 2f, new Vector3(-6f, 2f, -8f), "hitboxes: red shell, yellow sack, blue legs", At((20, "hitboxes")));
    }

    static async Task Obstacle()
    {
        await Cut();
        Floor();
        Block(new Vector3(0f, 1.5f, 9f), new Vector3(9f, 3f, 1f), null, new Color(.75f, .45f, .35f));
        BakeNav();
        await Spawn(Vector3.zero);
        PutPlayer(0f, 16f);
        NoSpecials();
        bool there = false;
        using var clip = new NpcClip(OutputRoot, "obstacle");
        await Roll(clip, 14f, new Vector3(-11f, 9f, -3f), "round a wall", i => i == 80 ? "ai-obstacle" : null, () => there, () => there = GTHealth.Instance.currentHealth < 1000f, true);
        Check(there, "she paths round a wall to reach the player");
    }

    // low enough to see the player over, too high for her hull.
    static async Task Gaps()
    {
        await Cut();
        Floor();
        foreach (var (z, gap) in new[] { (9f, -5f), (18f, 5f) })
        {
            const float wide = 3.4f;
            float left = gap - wide * .5f + 24f, right = 24f - gap - wide * .5f;
            Block(new Vector3(-24f + left * .5f, .9f, z), new Vector3(left, 1.8f, 1f), null, new Color(.75f, .45f, .35f));
            Block(new Vector3(24f - right * .5f, .9f, z), new Vector3(right, 1.8f, 1f), null, new Color(.75f, .45f, .35f));
        }
        BakeNav();
        await Spawn(Vector3.zero);
        PutPlayer(0f, 27f);
        NoSpecials();
        bool there = false, agent = false;
        float stuck = 0f, took = 0f;
        using var clip = new NpcClip(OutputRoot, "gaps");
        await Roll(clip, 20f, new Vector3(-10f, 13f, -8f), "through 3.4 m gaps", At((22, "ai-gaps-1"), (45, "ai-gaps-2")), () => there, () =>
        {
            took += .05f;
            agent |= Get<bool>("grounded") && gonarch.GetComponent<UnityEngine.AI.NavMeshAgent>().hasPath;
            stuck = Mathf.Max(stuck, Get<float>("blockedTime"));
            there = GTHealth.Instance.currentHealth < 1000f;
        });
        Check(agent, "her NavMeshAgent has a path");
        Check(!gonarch.GetComponent<Rigidbody>(), "she has no Rigidbody");
        Check(there && took < 7f && stuck < .5f, $"she fits through two 3.4 m gaps to reach the player in {took:F1} s, blocked for {stuck:F2} s at worst");
    }

    static async Task Crowd()
    {
        await Cut();
        Floor();
        BakeNav();
        var people = new List<Transform>();
        foreach (float x in new[] { -1.1f, 0f, 1.1f })
        {
            var one = Track(GameObject.CreatePrimitive(PrimitiveType.Capsule));
            one.transform.position = new Vector3(x, 1f, 12f);
            one.GetComponent<Renderer>().material.color = new Color(.4f, .75f, .4f);
            var walker = one.AddComponent<UnityEngine.AI.NavMeshAgent>();
            walker.baseOffset = 1f;
            people.Add(one.transform);
        }
        await Spawn(Vector3.zero);
        PutPlayer(0f, 26f);
        NoSpecials();
        bool there = false;
        float close = 99f, stuck = 0f;
        using var clip = new NpcClip(OutputRoot, "crowd");
        await Roll(clip, 15f, new Vector3(-10f, 9f, -6f), "people in the way", At((22, "ai-crowd")), () => there, () =>
        {
            foreach (var one in people) close = Mathf.Min(close, Vector2.Distance(new Vector2(one.position.x, one.position.z), new Vector2(gonarch.transform.position.x, gonarch.transform.position.z)));
            stuck = Mathf.Max(stuck, Get<float>("blockedTime"));
            there = GTHealth.Instance.currentHealth < 1000f;
        });
        Check(there && stuck < .5f, $"she goes round people in the way, {close:F1} m from the nearest, blocked for {stuck:F2} s at worst");
    }

    static async Task NoNavMesh()
    {
        await Cut();
        Floor();
        await Spawn(Vector3.zero);
        PutPlayer(0f, 14f);
        NoSpecials();
        bool there = false;
        using var clip = new NpcClip(OutputRoot, "no-navmesh");
        await Roll(clip, 8f, new Vector3(-9f, 5f, -5f), "no navmesh", At((20, "ai-no-navmesh")), () => there, () => there = GTHealth.Instance.currentHealth < 1000f, true);
        Check(there, "without a navmesh she still reaches the player");
    }

    static async Task FightNpcs()
    {
        await Cut();
        Floor();
        BakeNav();
        await Spawn(Vector3.zero);
        NoSpecials();
        var victims = new List<FixtureVictim>();
        foreach (float x in new[] { -3f, 3f })
        {
            var go = Track(new GameObject("victim"));
            go.transform.position = new Vector3(x, 0f, 8f);
            var look = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.Destroy(look.GetComponent<Collider>());
            look.transform.SetParent(go.transform, false);
            look.transform.localPosition = Vector3.up;
            look.GetComponent<Renderer>().material.color = new Color(.9f, .55f, .15f);
            var hull = go.AddComponent<CapsuleCollider>();
            hull.center = Vector3.up;
            hull.height = 2f;
            victims.Add(go.AddComponent<FixtureVictim>());
        }
        using var clip = new NpcClip(OutputRoot, "fight-npcs");
        await Roll(clip, 25f, new Vector3(-9f, 5f, -5f), "against NPCs", i => i == 60 ? "ai-fight-npcs" : null, () => victims.All(v => v.IsDead));
        await Roll(clip, 1f, new Vector3(-9f, 5f, -5f), "against NPCs");
        Check(victims.All(v => v.IsDead), "she kills two human NPCs");
    }

    static async Task Possession()
    {
        await Cut();
        Floor();
        await Spawn(Vector3.zero);
        gonarch.isBeingMindControlled = true;
        using var clip = new NpcClip(OutputRoot, "possession");
        var offset = new Vector3(-8f, 4f, -7f);
        Vector3 ahead = Vector3.forward;
        bool charge = (bool)Call("UsePossessedAbility", ahead, false);
        await Roll(clip, 9f, offset, "possessed, attack", At((70, "possess-charge")), () => !gonarch.Busy);
        bool claw = (bool)Call("UsePossessedAbility", ahead, false);
        await Roll(clip, 2.5f, offset, "possessed, attack again", At((12, "possess-melee")), () => !gonarch.Busy);
        Set("nextRange", 0f);
        Call("UsePossessedSecondary", ahead);
        bool spat = false;
        await Roll(clip, 4.2f, offset, "possessed, alt attack", At((46, "possess-spit")), () => !gonarch.Busy, () => spat |= Object.FindObjectsByType<Gonarch.GonarchSpit>(FindObjectsSortMode.None).Length > 0);
        bool taunted = (bool)Call("UsePossessedAbility", ahead, true);
        await Roll(clip, 3.2f, offset, "possessed, reload", At((30, "possess-taunt")), () => !gonarch.Busy);
        Set("nextBirth", 0f);
        bool born = (bool)Call("TryPossessedJump", ahead);
        await Roll(clip, 3f, offset, "possessed, jump", At((30, "possess-birth")));
        Check(charge && claw && spat && taunted && born && gonarch.Babies == 4, $"possession charges {charge}, claws {claw}, spits {spat}, taunts {taunted} and gives birth {born}");
    }

    static async Task Death()
    {
        await Cut();
        Floor();
        await Spawn(Vector3.zero, 150f);
        gonarch.disableThinking = true;
        using var clip = new NpcClip(OutputRoot, "death");
        Vector3 look = Vector3.up * 1.7f, from = look + new Vector3(-5f, 3.5f, -11f);
        for (int i = 0; i < 15; i++) await Frame(clip, from, look, "Gonarch  /  death");
        gonarch.TakeDamage(60000f, GTHealth.DamageType.Bullet);
        int apart = -1, most = 0;
        bool played = false, voiced = false, tracked = false, layered = false;
        var voice = Get<AudioSource>("deathSource");
        for (int i = 0; i < 110; i++)
        {
            most = Mathf.Max(most, Pieces.Length);
            if (gonarch && gonarch.animator && gonarch.animator.Current.name == "death") played = true;
            if (apart < 0 && most > 0)
            {
                apart = i;
                tracked = Pieces.All(p => GPhys.Plugin.Instance.createdObjects.Contains(p.gameObject));
                layered = Pieces.All(p => p.GetComponent<Collider>().includeLayers == Physics.AllLayers);
            }
            if (!gonarch && voice && voice.isPlaying) voiced = true;
            await Frame(clip, from, look, "Gonarch  /  death", i == 14 ? "death-start" : i == 32 ? "death-middle" : apart > 0 && i == apart + 2 ? "death-burst" : apart > 0 && i == apart + 14 ? "death-gibs" : i == 105 ? "death-end" : null);
        }
        Check(played, "she dies with the death animation");
        Check(most == 7 && Mathf.Abs(apart * .05f - 1.8f) < .2f, $"after {apart * .05f:F1} s she breaks into {most} pieces (addon: 7 at 1.8 s)");
        Check(voiced, "her death sounds carry on once she is gone");
        Check(tracked, "her pieces can be removed");
        Check(layered, "her pieces include every layer");
        Check(Pieces.All(p => p.transform.position.y > -1f), "the pieces land on the floor");
    }

    static readonly Vector3 Side = new Vector3(-8.5f, 1.6f, 0f);

    static async Task IkIdle()
    {
        await Cut();
        Floor();
        // one block under each corner of her stance, all different heights.
        float[] heights = { .15f, .55f, .4f, .75f };
        for (int i = 0; i < 4; i++)
            Block(new Vector3(i % 2 == 0 ? -1.7f : 1.7f, heights[i] * .5f, i < 2 ? -1.7f : 1.7f), new Vector3(3.3f, heights[i], 3.3f), null, Color.HSVToRGB(i * .2f, .25f, .75f));
        foreach (bool ik in new[] { false, true })
        {
            await Spawn(Vector3.up * .5f);
            gonarch.disableThinking = true;
            gonarch.animator.FootIK = ik;
            for (int i = 0; i < 40; i++) await Awaitable.NextFrameAsync();
            var log = new FeetLog(flatRest);
            using (var clip = new NpcClip(OutputRoot, ik ? "ik-idle" : "ik-idle-off"))
                for (int i = 0; i < 60; i++)
                {
                    log.Sample();
                    Vector3 look = gonarch.transform.position + Vector3.up * 1.1f;
                    await Frame(clip, look + Quaternion.Euler(0f, 20f + i * 1.5f, 0f) * new Vector3(0f, 1.2f, -7.5f), look, "Gonarch  /  standing on four heights  /  foot IK " + (ik ? "ON" : "OFF"), i == 20 ? ik ? "ik-idle-on" : "ik-idle-off" : null);
                }
            Done.Add("standing on four different heights, IK " + (ik ? "on: " : "off: ") + log.Text);
            if (ik) Check(log.WorstGap < .08f, $"standing IK keeps every foot within 8 cm of its block (worst {log.WorstGap * 100f:F1} cm)");
            Object.Destroy(gonarch.gameObject);
            await Awaitable.NextFrameAsync();
        }
    }

    static async Task Compare(string name, string title, float speed, float seconds, float limit, Action ground, params int[] stills)
    {
        foreach (bool ik in new[] { false, true })
        {
            await Cut();
            Floor();
            ground?.Invoke();
            Physics.SyncTransforms();
            await Spawn(new Vector3(0f, 0f, -5f));
            for (int i = 0; i < 10; i++) await Awaitable.NextFrameAsync();
            string clip = ik ? name : name + "-off";
            var log = await March(clip, title, speed, seconds, Side, ik, stills.Select((frame, n) => (frame, clip + "-" + (n + 1))).ToArray());
            Done.Add(title + ", IK " + (ik ? "on: " : "off: ") + log.Text);
            if (ik) Check(log.MeanGap < limit, $"{title}: planted feet average {log.MeanGap * 100f:F1} cm off the ground (limit {limit * 100f:F0})");
        }
    }

    static async Task IkFlat()
    {
        await Compare("ik-flat", "walking on the flat", 4.24f, 5f, .06f, null, 30, 60);
        await Compare("ik-flat-run", "running on the flat", 11.46f, 3f, .08f, null, 25);
    }

    static Task IkSlope() => Compare("ik-slope", "up and down a 15 degree slope", 4.24f, 6f, .12f, () =>
    {
        Quaternion up = Quaternion.Euler(-15f, 0f, 0f), down = Quaternion.Euler(15f, 0f, 0f);
        Block(new Vector3(0f, 0f, 3f) + up * new Vector3(0f, -.5f, 4f), new Vector3(12f, 1f, 8f), up);
        Block(new Vector3(0f, 8f * Mathf.Sin(15f * Mathf.Deg2Rad), 3f + 8f * Mathf.Cos(15f * Mathf.Deg2Rad)) + down * new Vector3(0f, -.5f, 4f), new Vector3(12f, 1f, 8f), down);
    }, 85, 130);

    static Task IkSteps() => Compare("ik-steps", "up a flight of steps", 4.24f, 5f, .12f, () =>
    {
        for (int i = 0; i < 8; i++) Block(new Vector3(0f, .15f * (i + 1), 2f + 1.4f * i + 20f), new Vector3(12f, .3f * (i + 1), 40f));
    }, 70, 110);

    static Task IkRubble() => Compare("ik-rubble", "over broken ground", 4.24f, 5f, .12f, () =>
    {
        UnityEngine.Random.InitState(3);
        for (int x = -3; x <= 3; x++)
            for (int z = 0; z < 12; z++)
            {
                float high = UnityEngine.Random.Range(.08f, .5f);
                Block(new Vector3(x * 1.5f, high * .5f, z * 1.5f), new Vector3(1.48f, high, 1.48f), null, Color.HSVToRGB(.1f, .15f, .5f + high * .7f));
            }
    }, 60, 100);
}
