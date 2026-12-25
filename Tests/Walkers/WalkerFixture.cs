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
using System.Threading.Tasks;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class WalkerFixture
{
    private const string Prefabs = "Assets/BundledAssets/GPhys/Prefabs/";
    private const string Key = "GPhys.TestWalker";
    private const string CreatureKey = "GPhys.TestWalker.Creature";
    private const string Output = "WalkerOutput";

    public static void Begin()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-walker");
        SessionState.SetString(CreatureKey, i >= 0 && i + 1 < args.Length ? args[i + 1] : "Strider");
        SessionState.SetBool(Key, true);
        foreach (string graph in Directory.GetFiles("Assets", "*.shadergraph", SearchOption.AllDirectories))
            AssetDatabase.ImportAsset(graph.Replace(Path.DirectorySeparatorChar, '/'), ImportAssetOptions.ForceUpdate);
        EditorSettings.asyncShaderCompilation = false;
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            Record(SessionState.GetString(CreatureKey, "Strider"));
        };
    }

    private sealed class Spec
    {
        public string Prefab;
        public float Size;
        public float BaseOffset;
        public float Walk;
        public float Run;
        public float TurnRate;
        public float SlipLimit;
        public string[] Curves;
        public LegTuning[] Tuning;
    }

    private static Spec For(string creature) => creature switch
    {
        "Strider" => new Spec
        {
            Prefab = "Strider_P", Size = 4f, BaseOffset = 14.5f, Walk = 1.8f, Run = 3.15f, TurnRate = 100f, SlipLimit = 0.45f,
            Curves = new[] { "LF", "RF", "HF" },
            Tuning = new[] { LegTuning.Strider, LegTuning.Strider, LegTuning.Strider },
        },
        "Hunter" => new Spec
        {
            Prefab = "Hunter_P", Size = 1f, Walk = 2f, Run = 3.5f, TurnRate = 250f, SlipLimit = 0.25f,
            Curves = new[] { "LeftFootDown", "RightFootDown", "HindFootDown" },
            Tuning = new[] { LegTuning.Hunter(0.028f), LegTuning.Hunter(0.028f), LegTuning.Hunter(0.0288f) },
        },
        _ => throw new ArgumentException($"Unknown walker '{creature}'."),
    };

    private static Material Mat(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader);
        m.SetColor("_BaseColor", color);
        m.color = color;
        return m;
    }

    private static GameObject Box(Vector3 centre, Vector3 size, Quaternion rotation, Material material)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.transform.SetPositionAndRotation(centre, rotation);
        box.transform.localScale = size;
        box.GetComponent<Renderer>().sharedMaterial = material;
        return box;
    }

    private static void BuildCourse(float h, float length)
    {
        Material floor = Mat(new Color(.25f, .29f, .31f));
        Material step = Mat(new Color(.42f, .38f, .33f));
        Material bump = Mat(new Color(.36f, .40f, .30f));
        float width = 14f * h;

        Box(new Vector3(0, -.5f, length * .5f), new Vector3(width * 3f, 1f, length * 2.5f), Quaternion.identity, floor);

        Box(new Vector3(0, .12f * h, length * .30f), new Vector3(width, .24f * h, length * .14f), Quaternion.identity, step);

        float rampLen = length * .12f, rise = .45f * h;
        float angle = Mathf.Atan2(rise, rampLen) * Mathf.Rad2Deg;
        Box(new Vector3(0, rise * .5f - .05f * h, length * .48f), new Vector3(width, .1f * h, Mathf.Sqrt(rampLen * rampLen + rise * rise)), Quaternion.Euler(-angle, 0, 0), step);
        Box(new Vector3(0, rise * .5f, length * .60f), new Vector3(width, rise, length * .12f), Quaternion.identity, step);

        var random = new System.Random(7);
        for (int i = 0; i < 26; i++)
        {
            float x = ((float)random.NextDouble() - .5f) * width * .9f;
            float z = length * (.70f + .3f * (float)random.NextDouble());
            float s = (.5f + (float)random.NextDouble()) * .7f * h;
            Box(new Vector3(x, 0, z), new Vector3(s, (.1f + .25f * (float)random.NextDouble()) * h, s),
                Quaternion.Euler(0, (float)random.NextDouble() * 90f, 0), bump);
        }

        for (int i = 0; i < 18; i++)
        {
            float x = ((float)random.NextDouble() - .5f) * width * .6f;
            float z = length * 1.1f + ((float)random.NextDouble() - .5f) * 3f * h;
            float s = (.6f + (float)random.NextDouble()) * 1.2f * h;
            Box(new Vector3(x, 0, z), new Vector3(s, (.15f + .3f * (float)random.NextDouble()) * h, s),
                Quaternion.Euler(0, (float)random.NextDouble() * 90f, 0), step);
        }
    }

    private static async void Record(string creature)
    {
        string output = Path.GetFullPath(Output);
        try
        {
            Directory.CreateDirectory(output);
            ShaderUtil.allowAsyncCompilation = false;
            Spec spec = For(creature);
            float h = spec.Size;
            float length = spec.Walk * 12f;
            BuildCourse(h, length);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.38f, .40f, .45f);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + spec.Prefab + ".prefab");
            Require(prefab, $"Could not load {spec.Prefab}.");
            var instance = Object.Instantiate(prefab, new Vector3(0, spec.BaseOffset, -length * .1f), Quaternion.Euler(0, 90f, 0));
            foreach (var agent in instance.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) Object.Destroy(agent);
            foreach (var body in instance.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
            foreach (var ps in instance.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var source in instance.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;

            var animator = instance.GetComponentInChildren<Animator>();
            Require(animator, $"{spec.Prefab} has no Animator.");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>();
            Require(renderers.Length > 0, $"{spec.Prefab} has no skinned meshes.");
            foreach (var r in renderers) r.updateWhenOffscreen = true;

            await Awaitable.NextFrameAsync();
            Bounds bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float height = Mathf.Max(bounds.size.y, spec.BaseOffset * 1.2f);
            Debug.Log($"[WalkerFixture] {creature} bounds {bounds.size} pipeline={UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.name}");
            foreach (var r in renderers)
                foreach (var m in r.sharedMaterials)
                {
                    Debug.Log($"[WalkerFixture] renderer {r.name} material {(m ? m.name : "null")} shader {(m && m.shader ? m.shader.name : "null")} supported={(m && m.shader && m.shader.isSupported)} hasError={(m && m.shader && ShaderUtil.ShaderHasError(m.shader))} passes={(m ? m.passCount : 0)}");
                    if (m && m.shader)
                        foreach (var msg in ShaderUtil.GetShaderMessages(m.shader))
                            Debug.Log($"[WalkerFixture] shader message {msg.severity} {msg.platform}: {msg.message} {msg.messageDetails}");
                }

            var host = instance.AddComponent<WalkerHost>();
            host.animator = animator;
            host.baseOffset = spec.BaseOffset;
            string[] bones = { "LTarget", "RTarget", "HTarget" };
            for (int i = 0; i < 3; i++) host.AddLeg(bones[i], spec.Curves[i], spec.Tuning[i]);
            host.BindLegs();

            using var frames = new Frames(Path.Combine(output, "frames"));
            Time.captureFramerate = 60;
            const float dt = 1f / 60f;

            float yaw = 90f, speed = 0f, moveX = 0f, moveZ = 0f;
            float targetYaw = 90f;
            Vector3 heading = Vector3.forward;
            Vector3 camFocus = instance.transform.position + Vector3.up * (height * .45f - spec.BaseOffset);
            float maxSlip = 0f, maxReach = 0f;
            string phase = "settle";
            var trace = new List<string> { "frame,phase,leg,rx,ry,rz,ax,ay,az,tx,ty,tz,px,py,pz,lx,ly,lz,planted,stepping,blend,contact,mode" };
            string V(Vector3 v) => $"{v.x:F3},{v.y:F3},{v.z:F3}";
            var phaseSlip = new Dictionary<string, float>();
            var phaseReach = new Dictionary<string, float>();
            var plantStart = new Dictionary<LegIK, Vector3>();
            var wasLocked = new Dictionary<LegIK, bool>();
            int frame = 0;

            float GroundAt(Vector3 p)
            {
                var hits = Physics.RaycastAll(p + Vector3.up * 3f * h, Vector3.down, 8f * h);
                float best = float.NegativeInfinity;
                foreach (var hit in hits)
                    if (!hit.transform.IsChildOf(instance.transform) && hit.point.y > best) best = hit.point.y;
                return float.IsNegativeInfinity(best) ? 0f : best;
            }

            host.onLateUpdate = () =>
            {
                if (frame == 0) return;
                foreach (LegIK leg in host.legs)
                {
                    Transform tip = host.tips[leg];
                    trace.Add(string.Join(",", frame, phase, leg.name, V(instance.transform.position), V(leg.transform.position), V(leg.FootPosition), V(tip.position),
                        V(leg.LockPosition), leg.Planted ? 1 : 0, leg.Stepping ? 1 : 0, leg.PlantBlend.ToString("F2"), leg.Contact.ToString("F2"), leg.mode));
                    bool locked = leg.Planted && !leg.Stepping && leg.PlantBlend > .98f && !leg.OverrideActive && !leg.Frozen;
                    if (frame < 30) locked = false;
                    if (locked && (!wasLocked.TryGetValue(leg, out bool was) || !was))
                        plantStart[leg] = tip.position;
                    else if (locked)
                    {
                        Vector3 d = tip.position - plantStart[leg];
                        d.y = 0f;
                        maxSlip = Mathf.Max(maxSlip, d.magnitude);
                        phaseSlip[phase + "/" + leg.name] = Mathf.Max(phaseSlip.TryGetValue(phase + "/" + leg.name, out float ps) ? ps : 0f, d.magnitude);
                    }
                    wasLocked[leg] = locked;
                    if (frame > 60 && (leg.Planted || leg.Frozen))
                    {
                        float reach = Vector3.Distance(tip.position, leg.FootPosition);
                        maxReach = Mathf.Max(maxReach, reach);
                        phaseReach[phase + "/" + leg.name] = Mathf.Max(phaseReach.TryGetValue(phase + "/" + leg.name, out float pr) ? pr : 0f, reach);
                    }
                }
            };

            async Task Run(float seconds, string name = null)
            {
                if (name != null) phase = name;
                int ticks = Mathf.RoundToInt(seconds / dt);
                for (int i = 0; i < ticks; i++)
                {
                    await Awaitable.NextFrameAsync();
                    frame++;

                    yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, spec.TurnRate * dt);
                    Transform root = instance.transform;
                    root.rotation = Quaternion.Euler(0, yaw, 0);
                    Vector3 p = root.position + heading * speed * dt;
                    p.y = Mathf.MoveTowards(p.y, GroundAt(p) + spec.BaseOffset, Mathf.Max(spec.Walk, speed) * .8f * dt + .002f);
                    root.position = p;

                    Vector3 local = root.InverseTransformDirection(heading * speed) / Mathf.Max(.01f, speed > 0f ? speed : spec.Walk);
                    animator.SetFloat("MoveX", Mathf.Lerp(animator.GetFloat("MoveX"), speed > 0 ? local.x : moveX, .11f));
                    animator.SetFloat("MoveZ", Mathf.Lerp(animator.GetFloat("MoveZ"), speed > 0 ? local.z : moveZ, .11f));
                    host.probeCeiling = bounds.center.y - instance.transform.position.y + root.position.y;


                    camFocus = Vector3.Lerp(camFocus, root.position + Vector3.up * (height * .5f - spec.BaseOffset), .03f);
                    Vector3 view = camFocus + new Vector3(.85f, .28f, -.55f).normalized * height * (spec.BaseOffset > 0f ? 1.35f : 1.75f);
                    if (frame % 3 == 0) frames.Capture(view, Quaternion.LookRotation(camFocus - view));
                }
            }

            void Cross(string state) => animator.CrossFadeInFixedTime(state, .2f, 0);

            void Walk(float v, Vector3 dir, bool face)
            {
                speed = v;
                heading = dir.normalized;
                host.moving = v > 0f;
                if (face) targetYaw = Quaternion.LookRotation(heading).eulerAngles.y;
            }

            Walk(0, Vector3.forward, false);
            await Run(1.5f, "settle");
            int beforeTurn = host.proceduralPlants;
            targetYaw = 0f;
            await Run(2.5f, "turn");
            targetYaw = 40f;
            await Run(2f, "turn2");
            int turnSteps = host.proceduralPlants - beforeTurn;

            if (creature == "Strider")
            {
                Cross("DefaultMovement");
                Walk(spec.Walk, Vector3.forward, true);
                await Run(9f, "walk");
                Walk(spec.Walk, new Vector3(.7f, 0, .7f), false);
                await Run(3.5f, "diagonal");
                Walk(spec.Walk, Vector3.forward, true);
                await Run(4f, "walk2");
                Walk(0, Vector3.forward, false);
                await Run(2.5f, "stop");
                targetYaw = 120f;
                await Run(2.5f, "stopturn");
                host.moving = true;
                Cross("Crouch");
                await Run(3f, "crouch");
                Cross("Stand");
                await Run(3f, "stand");
                host.moving = false;
                await Run(1.5f, "idle");
            }
            else
            {
                Cross("Locomotion");
                Walk(spec.Walk, Vector3.forward, true);
                await Run(5f, "walk");
                Cross("Canter");
                Walk(spec.Run, Vector3.forward, true);
                await Run(3.5f, "canter");
                Cross("Locomotion");
                Walk(spec.Walk, new Vector3(-.7f, 0, .7f), false);
                await Run(2.5f, "diagonal");
                Walk(spec.Walk, Vector3.forward, true);
                await Run(2f, "walk2");
                Walk(0, Vector3.forward, false);
                await Run(2f, "stop");
                targetYaw = 150f;
                await Run(1.5f, "stopturn");

                host.moving = true;
                Cross("Plant");
                await Run(1.05f, "plant");
                foreach (LegIK leg in host.legs) leg.Freeze();
                await Run(2f, "planted");
                foreach (LegIK leg in host.legs) leg.Unfreeze();
                Cross("UnPlant");
                await Run(1.1f, "unplant");
                Cross("Locomotion");
                host.moving = false;
                await Run(1f, "idle");

                host.moving = true;
                host.legs[1].SetAnimated(true);
                Cross("MeleeRight");
                await Run(1.1f, "melee");
                host.legs[1].SetAnimated(false);
                Cross("Locomotion");
                host.moving = false;
                await Run(1.5f, "idle");
            }

            host.onLateUpdate = null;
            var report = new List<string>
            {
                $"creature={creature} frames={frame} bounds={bounds.size}",
                $"curvePlants={string.Join(",", host.legs.Select(l => host.curvePlants[l]))} proceduralPlants={host.proceduralPlants} turnSteps={turnSteps}",
                $"maxPlantedSlip={maxSlip:F3}m (limit {spec.SlipLimit}) maxReachError={maxReach:F3}m",
            };
            foreach (var kv in phaseSlip.OrderBy(k => k.Key)) report.Add($"  slip {kv.Key} = {kv.Value:F3}");
            foreach (var kv in phaseReach.OrderBy(k => k.Key)) report.Add($"  reach {kv.Key} = {kv.Value:F3}");
            File.WriteAllLines(Path.Combine(output, "stats.txt"), report);
            File.WriteAllLines(Path.Combine(output, "trace.csv"), trace);
            Debug.Log("[WalkerFixture] " + string.Join(" | ", report));

            foreach (LegIK leg in host.legs)
                Require(host.curvePlants[leg] >= 3, $"{leg.name} only planted {host.curvePlants[leg]} times from its contact curve.");
            Require(turnSteps >= 2, $"Turning on the spot only produced {turnSteps} procedural re-steps.");
            Require(maxSlip <= spec.SlipLimit, $"A planted foot slid {maxSlip:F3}m (limit {spec.SlipLimit}).");

            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception failure)
        {
            File.WriteAllText(Path.Combine(output, "result.txt"), failure.ToString());
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }

    private static void Require(Object valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }

    internal sealed class Frames : IDisposable
    {
        private readonly string output;
        private readonly Camera camera;
        private readonly RenderTexture target;
        private readonly Texture2D texture;
        private int frame;

        internal Frames(string directory)
        {
            output = directory;
            Directory.CreateDirectory(directory);
            camera = new GameObject("Walker fixture capture").AddComponent<Camera>();
            camera.enabled = false;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 400f;
            camera.fieldOfView = 50f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.55f, .62f, .70f);
            target = new RenderTexture(960, 540, 24);
            camera.targetTexture = target;
            texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        }

        internal void Capture(Vector3 position, Quaternion rotation)
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            File.WriteAllBytes(Path.Combine(output, $"{frame++:D4}.jpg"), texture.EncodeToJPG(88));
            RenderTexture.active = previous;
        }

        public void Dispose()
        {
            Object.Destroy(camera.gameObject);
            Object.Destroy(target);
            Object.Destroy(texture);
        }
    }
}
