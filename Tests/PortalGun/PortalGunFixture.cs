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

// Holds the real gun in the real gorilla's hands and uses it: mouse, right hand, left hand, somebody else's copy.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GorillaLocomotion;
using GPhys;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class PortalGunFixture
{
    const string Prefabs = "Assets/BundledAssets/GPhys/Prefabs/";
    static readonly List<string> report = new(), failures = new();
    static Camera camera;
    static ControllerInputPoller pads;
    static VRRig rig;
    static PortalGun gun;
    static Transform[] claws;
    static readonly Transform[] hands = new Transform[2];
    static readonly Pose[] aims = new Pose[2];
    static readonly Transform[] lowers = new Transform[2];
    static readonly Vector3[] tips = new Vector3[2];
    static readonly List<string> errors = new();
    static bool aiming;

    static PortalGunFixture() => EditorApplication.playModeStateChanged += s =>
    {
        if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("portalgun", false)) Check();
    };

    public static void Run()
    {
        try
        {
            string from = Environment.GetEnvironmentVariable("GPHYS_PORTALGUN");
            if (!string.IsNullOrEmpty(from)) ImportPortalGun.Build(from);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            SessionState.SetBool("portalgun", true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            File.WriteAllText("portalgun-report.txt", "FAIL " + e);
            EditorApplication.Exit(3);
        }
    }

    static void Note(string line) => report.Add(line);
    static void Expect(bool ok, string what)
    {
        report.Add((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures.Add(what);
    }

    static async Awaitable Frames(int n) { for (int i = 0; i < n; i++) await Awaitable.NextFrameAsync(); }
    static async Awaitable Wait(float seconds) { float until = Time.time + seconds; while (Time.time < until) await Awaitable.NextFrameAsync(); }

    static Material Mat(Color colour)
    {
        var made = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        made.SetColor("_BaseColor", colour);
        return made;
    }

    static GameObject Box(string name, Vector3 at, Vector3 size, Color colour)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.position = at;
        box.transform.localScale = size;
        box.GetComponent<Renderer>().sharedMaterial = Mat(colour);
        return box;
    }

    static Rigidbody Prop(string name, Vector3 at, float size, float mass)
    {
        var box = Box(name, at, Vector3.one * size, new Color(.7f, .45f, .2f));
        var body = box.AddComponent<Rigidbody>();
        body.mass = mass;
        box.AddComponent<PhysicObject>().rb = body;
        box.AddComponent<PortalObject>();
        return body;
    }

    static async void Check()
    {
        int exit = 1;
        try
        {
            SessionState.SetBool("portalgun", false);
            Application.logMessageReceived += (m, st, kind) => { if (kind is LogType.Exception or LogType.Error or LogType.Assert) errors.Add(m.Split('\n')[0]); };
            Time.captureFramerate = 60;
            UnityEngine.Random.InitState(99);
            World();
            await Frames(3);
            if (Environment.GetEnvironmentVariable("GPHYS_HANDS") is { Length: > 0 } into)
            {
                MeasureHands(into);
                EditorApplication.Exit(0);
                return;
            }
            PrefabLooksRight();
            await Desktop();
            await Placement();
            await Carrying();
            await Through();
            await Hands();
            await SomebodyElse();
            await PutAway();
            Expect(Log.Bad.Count == 0 && errors.Count == 0, "nothing complained: " + string.Join(" | ", Log.Bad.Concat(errors).Distinct().Take(8)));
            Note("sounds: " + string.Join(", ", GSounds.Played.GroupBy(s => s).Select(g => g.Key + " x" + g.Count())));
            exit = failures.Count == 0 ? 0 : 2;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            failures.Add("threw " + e);
            report.Add("FAIL  " + e);
        }
        report.Add(failures.Count == 0 ? "PASS" : $"FAILED {failures.Count}");
        File.WriteAllLines("portalgun-report.txt", report);
        EditorApplication.Exit(exit);
    }

    static void World()
    {
        Directory.CreateDirectory("Shots");
        camera = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.55f, .62f, .68f);
        camera.fieldOfView = 70f;
        camera.nearClipPlane = .02f;
        camera.targetTexture = new RenderTexture(1280, 800, 24);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.3f;
        sun.transform.rotation = Quaternion.Euler(48f, 28f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.55f, .56f, .6f);
        Box("Floor", new Vector3(0f, -.1f, 4f), new Vector3(16f, .2f, 20f), new Color(.45f, .45f, .47f));
        Box("Wall", new Vector3(0f, 2.5f, 8.1f), new Vector3(12f, 5f, .2f), new Color(.82f, .83f, .85f));
        Box("Side", new Vector3(6.1f, 2.5f, 3f), new Vector3(.2f, 5f, 10f), new Color(.75f, .78f, .72f));
        Box("Pillar", new Vector3(-4f, 1.5f, 5f), new Vector3(.5f, 3f, .5f), new Color(.5f, .3f, .3f));

        pads = ControllerInputPoller.instance = new GameObject("Pads").AddComponent<ControllerInputPoller>();
        var player = new GameObject("Player").AddComponent<GTPlayer>();
        GTPlayer.Instance = player;
        var weight = player.gameObject.AddComponent<Rigidbody>();
        weight.useGravity = false;
        weight.constraints = RigidbodyConstraints.FreezeRotation;
        var body = new GameObject("Body").AddComponent<CapsuleCollider>();
        body.transform.SetParent(player.transform, false);
        body.transform.localPosition = new Vector3(0f, .9f, 0f);
        body.radius = .2f;
        body.height = .8f;
        player.bodyCollider = body;
        var head = new GameObject("Head").AddComponent<SphereCollider>();
        head.transform.SetParent(player.transform, false);
        head.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        head.radius = .12f;
        player.headCollider = head;

        var gorilla = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GorillaTag/Prefabs/Gorilla Player Networked.prefab"));
        foreach (var b in gorilla.GetComponentsInChildren<Behaviour>(true)) if (b) b.enabled = false;
        foreach (var c in gorilla.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var r in gorilla.GetComponentsInChildren<Rigidbody>(true)) r.isKinematic = true;
        rig = gorilla.AddComponent<VRRig>();
        foreach (bool left in new[] { true, false })
        {
            var centre = gorilla.GetComponentsInChildren<Transform>(true).First(t => t.name == "CenterHand" && t.parent.name == (left ? "hand.L" : "hand.R"));
            hands[left ? 0 : 1] = centre.parent;
            (left ? rig.leftHand : rig.rightHand).rigTarget = centre.parent;
            if (left) rig.leftHandTransform = centre; else rig.rightHandTransform = centre;
        }
        rig.transform.position = new Vector3(0f, 1.5f, -.05f);
        foreach (int i in new[] { 0, 1 })
        {
            lowers[i] = rig.transform.FindBone(i == 0 ? "forearm.L" : "forearm.R");
            tips[i] = lowers[i].InverseTransformPoint(hands[i].position);
        }
        GorillaTagger.Instance = new GameObject("Tagger").AddComponent<GorillaTagger>();
        GorillaTagger.Instance.offlineVRRig = rig;
        rig.gameObject.AddComponent<FingerDriver>();
        LateAction.Early = () => { if (aiming) PoseArms(); };
        new GameObject("Late").AddComponent<LateAction>();

        Plugin.Instance = new GameObject("Plugin").AddComponent<Plugin>();
        Plugin.Instance.Prefabs.Load = name => AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + name + ".prefab");
        GSounds.Load = name => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/BundledAssets/GPhys/Audio/PortalGun/" + name + ".wav");
        gun = Plugin.Instance.SpawnPortalGun().GetComponent<PortalGun>();
        claws = new[] { "claw1", "claw2", "claw3" }.Select(n => gun.transform.FindBone(n)).ToArray();
        aims[0] = new Pose(new Vector3(-.3f, 1f, .25f), Quaternion.identity);
        aims[1] = new Pose(new Vector3(.25f, 1.15f, .35f), Quaternion.identity);
        aiming = true;
        gun.devHoldable.OnSelect();
    }

    // points the gun-side of a hand, the arm bends to follow.
    static void PoseArms()
    {
        for (int i = 0; i < 2; i++)
        {
            var hand = hands[i];
            var centre = hand.Find("CenterHand");
            Quaternion turn = aims[i].rotation * Quaternion.Inverse(Quaternion.LookRotation(Vector3.up, Vector3.forward)) * Quaternion.Inverse(centre.localRotation);
            Transform lower = lowers[i], upper = lower.parent;
            for (int k = 0; k < 12; k++)
                foreach (var joint in new[] { lower, upper })
                    joint.rotation = Quaternion.FromToRotation(lower.TransformPoint(tips[i]) - joint.position, aims[i].position - joint.position) * joint.rotation;
            hand.SetPositionAndRotation(aims[i].position, turn);
        }
    }

    static void AimAt(Vector3 from, Vector3 at)
    {
        var turn = Quaternion.LookRotation(at - from);
        if (HEVSuit.IsDesktop)
        {
            camera.transform.SetPositionAndRotation(from, turn);
            aims[1] = new Pose(from + turn * new Vector3(.2f, -.24f, .36f), turn);
            return;
        }
        int hand = gun.devHoldable.InLeftHand ? 0 : 1;
        aims[hand] = new Pose(from, turn);
    }

    static float Spread() => (Vector3.Distance(claws[0].position, claws[1].position) + Vector3.Distance(claws[1].position, claws[2].position) + Vector3.Distance(claws[2].position, claws[0].position)) / 3f;

    static bool Faces(GunPortal hole, Vector3 normal) => hole && Vector3.Dot(hole.Portal.Pose.Normal, normal) > .999f;

    static void Shoot(string name, Vector3 from, Vector3 at, float fov = 40f)
    {
        var (p, r, f) = (camera.transform.position, camera.transform.rotation, camera.fieldOfView);
        if (from != at) camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
        camera.fieldOfView = fov;
        camera.Render();
        RenderTexture.active = camera.targetTexture;
        var shot = new Texture2D(1280, 800, TextureFormat.RGB24, false);
        shot.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
        File.WriteAllBytes($"Shots/{name}.png", shot.EncodeToPNG());
        Object.Destroy(shot);
        camera.transform.SetPositionAndRotation(p, r);
        camera.fieldOfView = f;
    }

    // both hands at every curl, in the space the gun gets held in. fit_grip.py works out the rest.
    static void MeasureHands(string into)
    {
        var driver = rig.GetComponent<FingerDriver>();
        using var file = new StreamWriter(into);
        for (int step = 0; step <= 20; step++)
        {
            FingerDriver.Force = step / 20f;
            driver.LateUpdate();
            for (int i = 0; i < 2; i++)
                foreach (var (finger, a, b, c) in HandSkin(i == 0))
                    file.WriteLine(string.Join(" ", new[] { i, step, finger, a.x, a.y, a.z, b.x, b.y, b.z, c.x, c.y, c.z }.Select(v => v.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture))));
        }
        FingerDriver.Force = null;
    }

    static IEnumerable<(int finger, Vector3 a, Vector3 b, Vector3 c)> HandSkin(bool left)
    {
        var hand = hands[left ? 0 : 1];
        var centre = left ? rig.leftHandTransform : rig.rightHandTransform;
        foreach (var skin in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            // the gun hangs off the hand as well.
            if (skin.transform.IsChildOf(gun.transform) || !skin.sharedMesh || !skin.sharedMesh.isReadable || !skin.bones.Any(b => b && b.IsChildOf(hand))) continue;
            var kind = skin.bones.Select(b => !b || !b.IsChildOf(hand) ? -1 : b.name.StartsWith("thumb") ? 0 : b.name.StartsWith("f_index") ? 1 : b.name.StartsWith("f_middle") ? 2 : 3).ToArray();
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            var weights = skin.sharedMesh.boneWeights;
            var points = baked.vertices.Select(v => centre.InverseTransformPoint(skin.transform.TransformPoint(v))).ToArray();
            var corners = baked.triangles;
            for (int t = 0; t < corners.Length; t += 3)
            {
                int k = kind[weights[corners[t]].boneIndex0];
                if (k >= 0 && kind[weights[corners[t + 1]].boneIndex0] >= 0 && kind[weights[corners[t + 2]].boneIndex0] >= 0)
                    yield return (k, points[corners[t]], points[corners[t + 1]], points[corners[t + 2]]);
            }
            Object.Destroy(baked);
        }
    }

    // how much of the handle has hand within 6 mm of it, the usual gap, and the closest any of it gets to the middle.
    static (int around, float gap, float nearest) Wrap(bool left, int finger)
    {
        var centre = left ? rig.leftHandTransform : rig.rightHandTransform;
        // measured across the handle, whichever way it leans.
        var sides = Enumerable.Repeat(.02f, 36).ToArray();
        float nearest = 1f;
        foreach (var (part, a, b, c) in HandSkin(left))
        {
            if (part != finger && part != 3) continue;
            for (int i = 0; i <= 5; i++)
                for (int j = 0; j <= 5 - i; j++)
                {
                    Vector3 at = a + (b - a) * (i / 5f) + (c - a) * (j / 5f);
                    at = gun.transform.Find("Model").InverseTransformPoint(centre.TransformPoint(at)) - ImportPortalGun.Handle;
                    if (finger == 1 ? at.y < .003f || at.y > .034f : at.y > -.003f || at.y < -.034f) continue;
                    float off = new Vector2(at.x, at.z).magnitude;
                    nearest = Mathf.Min(nearest, off);
                    int side = Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(at.z, at.x) * Mathf.Rad2Deg, 359.9f) / 10f);
                    sides[side] = Mathf.Min(sides[side], Mathf.Max(0f, off - .0062f));
                }
        }
        return (sides.Count(s => s < .006f) * 10, sides.Average(), nearest);
    }

    static void PrefabLooksRight()
    {
        Note("---- the prefab");
        var bones = gun.GetComponentInChildren<SkinnedMeshRenderer>().bones;
        Expect(bones.Length == 21 && !bones.Any(b => b.name.Contains("Arm_") || b.name.Contains("Hand") || b.name.Contains("Finger")), $"only the gun's own {bones.Length} bones, no arms");
        var clips = gun.GetComponentInChildren<Animator>().runtimeAnimatorController.animationClips.Select(c => c.name).OrderBy(n => n).ToArray();
        Expect(clips.Length == 10, "all ten animations: " + string.Join(", ", clips));
        Vector3 muzzle = gun.transform.InverseTransformPoint(gun.shootPoint.position);
        Expect(Mathf.Abs(muzzle.z - .566f) < .03f && Mathf.Abs(muzzle.x) < .02f && Vector3.Angle(gun.shootPoint.forward, gun.transform.forward) < 1f, $"the barrel points forwards, muzzle at {muzzle:F3}");
        Expect(gun.transform.lossyScale == Vector3.one || (gun.transform.lossyScale - Vector3.one).magnitude < .01f, "real size in the hand");
    }

    static async Awaitable Desktop()
    {
        Note("---- mouse");
        HEVSuit.IsDesktop = DesktopMouse.Active = true;
        AimAt(new Vector3(0f, 1.6f, 0f), new Vector3(-1.5f, 1.8f, 8f));
        Expect(gun.AnimationState == "draw", "comes out with the draw animation");
        await Frames(12);
        Shoot("pc_draw", camera.transform.position, camera.transform.position + camera.transform.forward, 70f);
        await Wait(1.3f);
        Expect(gun.AnimationState == "idle", "then idles, " + gun.AnimationState);
        Shoot("pc_idle", camera.transform.position, camera.transform.position + camera.transform.forward, 70f);
        float idle = Spread();

        Vector3 rest = gun.shootPoint.position;
        DesktopMouse.Attack = true;
        await Frames(1);
        DesktopMouse.Attack = false;
        Expect(gun.AnimationState == "fire1", "left click fires");
        float least = idle, kick = 0f;
        for (int i = 0; i < 40; i++)
        {
            await Frames(1);
            least = Mathf.Min(least, Spread());
            kick = Mathf.Max(kick, Vector3.Distance(rest, gun.shootPoint.position));
            if (i == 5) Shoot("pc_fire", camera.transform.position, camera.transform.position + camera.transform.forward, 70f);
        }
        Expect(least < idle * .9f && kick > .003f, $"claws snap in when it fires ({idle:F3} to {least:F3} m) and it kicks {kick * 100f:F1} cm");
        var blue = gun.PortalOf(false);
        Expect(blue && !gun.PortalOf(true), "that's a blue one");
        Expect(Faces(blue, Vector3.back) && Mathf.Abs(blue.Portal.Pose.Center.z - 8f) < .05f && Vector3.Dot(blue.Portal.Pose.Rotation * Vector3.up, Vector3.up) > .99f, "flat on the wall and upright");
        if (blue) Note($"hole radius {blue.Portal.Radius:F2}, rim {blue.transform.FindBone("Rim").GetComponent<Renderer>().bounds.size:F2}");

        AimAt(new Vector3(0f, 1.6f, 0f), new Vector3(1.6f, 1.8f, 8f));
        await Frames(2);
        DesktopMouse.Attack2 = true;
        await Frames(1);
        DesktopMouse.Attack2 = false;
        await Wait(.6f);
        var orange = gun.PortalOf(true);
        Expect(orange && blue.Portal.OtherPortal == orange.Portal && orange.Portal.OtherPortal == blue.Portal, "right click does the orange one and they're joined up");
        Shoot("pc_portals", new Vector3(0f, 1.7f, 1.5f), new Vector3(0f, 1.6f, 8f), 60f);

        var before = blue.transform.position;
        AimAt(new Vector3(0f, 1.6f, 0f), new Vector3(-3.5f, 2f, 8f));
        await Frames(2);
        DesktopMouse.Attack = true;
        await Wait(1.25f);
        DesktopMouse.Attack = false;
        await Wait(.5f);
        int shots = PhysNetworking.Sent.Count(s => s.action == "portalfire");
        Expect(shots == 5, $"holding it repeats every half second, {shots - 2} shots in 1.25 s");
        Expect(gun.PortalOf(false) == blue && Vector3.Distance(before, blue.transform.position) > 1.5f && blue.Portal.OtherPortal == orange.Portal, "a second blue moves the first");

        // swinging the view leaves the gun behind a little.
        var model = gun.transform.Find("Model");
        float most = 0f, jump = 0f;
        Quaternion last = model.localRotation, still = last;
        for (int i = 0; i < 40; i++)
        {
            AimAt(new Vector3(0f, 1.6f, 0f), Quaternion.Euler(0f, i * 1.5f, 0f) * Vector3.forward * 5f + Vector3.up * 1.6f);
            await Frames(1);
            most = Mathf.Max(most, Quaternion.Angle(still, model.localRotation));
            jump = Mathf.Max(jump, Quaternion.Angle(last, model.localRotation));
            last = model.localRotation;
        }
        await Wait(1f);
        Expect(most > .5f && most < 6f && jump < 1f && Quaternion.Angle(still, model.localRotation) < .1f, $"sways {most:F1} degrees when you look round, {jump:F2} a frame at most, and settles");
    }

    static async Awaitable Fire(bool orange)
    {
        await Wait(.25f);
        if (HEVSuit.IsDesktop)
        {
            if (orange) DesktopMouse.Attack2 = true; else DesktopMouse.Attack = true;
        }
        else Press(orange ? "primary" : "trigger", gun.devHoldable.InLeftHand, true);
        await Frames(1);
        DesktopMouse.Attack = DesktopMouse.Attack2 = false;
        Press("primary", true, false); Press("primary", false, false); Press("trigger", true, false); Press("trigger", false, false);
        await Wait(.65f);
    }

    static void Press(string button, bool left, bool down)
    {
        switch (button)
        {
            case "trigger": if (left) pads.leftTrigger = down ? 1f : 0f; else pads.rightTrigger = down ? 1f : 0f; break;
            case "primary": if (left) pads.leftControllerPrimaryButton = down; else pads.rightControllerPrimaryButton = down; break;
            case "secondary": if (left) pads.leftControllerSecondaryButton = down; else pads.rightControllerSecondaryButton = down; break;
            case "grip": if (left) pads.leftGrab = down; else pads.rightGrab = down; break;
        }
    }

    static async Awaitable Placement()
    {
        Note("---- where they'll go");
        Vector3 eye = new Vector3(0f, 1.6f, 0f);
        var blue = gun.PortalOf(false);
        async Awaitable<bool> Moves(Vector3 at, Vector3? stand = null)
        {
            var was = blue.transform.position;
            AimAt(stand ?? eye, at);
            await Fire(false);
            return Vector3.Distance(was, blue.transform.position) > .01f;
        }
        int fizzles = GSounds.Played.Count(s => s == "portal_invalid_surface3");
        Expect(!await Moves(new Vector3(-4f, 1.5f, 4.75f)), "a pillar's too thin");
        var crate = Prop("Loose crate", new Vector3(3f, 1.25f, 4f), 2.5f, 40f);
        await Wait(.3f);
        Expect(!await Moves(new Vector3(3f, 1.3f, 2.75f)), "not on something that moves");
        Object.Destroy(crate.gameObject);
        await Frames(2);
        Expect(!await Moves(new Vector3(0f, 40f, 5f)), "the sky doesn't count");
        Expect(GSounds.Played.Count(s => s == "portal_invalid_surface3") == fizzles + 3, "and each of those fizzled");

        Expect(await Moves(new Vector3(0f, .25f, 8f)) && blue.Portal.Pose.Center.y > .95f, $"shot at the skirting board it shuffles up, middle at {blue.Portal.Pose.Center.y:F2} m");
        Expect(await Moves(new Vector3(-5.9f, 2f, 8f), new Vector3(-5f, 1.6f, 6f)) && blue.Portal.Pose.Center.x > -5.5f, $"and in from the end of the wall, {blue.Portal.Pose.Center.x:F2}");
        Expect(await Moves(new Vector3(0f, 0f, 3f)) && Faces(blue, Vector3.up) && Vector3.Dot(blue.Portal.Pose.Rotation * Vector3.up, Vector3.forward) > .95f, "on the floor it points away from you");
        AimAt(eye, new Vector3(1.5f, 2f, 8f));
        await Fire(true);
        Expect(await Moves(new Vector3(1.7f, 2f, 8f)), "blue next to orange still lands");
        Vector3 apart = blue.Portal.Pose.Center - gun.PortalOf(true).Portal.Pose.Center;
        Expect(new Vector2(apart.x / 1.22f, apart.y / 2.14f).magnitude >= .99f, $"but beside it, {apart.magnitude:F2} m over");
    }

    static async Awaitable Use()
    {
        await Wait(.2f);
        if (HEVSuit.IsDesktop) gun.Use();
        else
        {
            Press("secondary", gun.devHoldable.InLeftHand, true);
            await Frames(2);
            Press("secondary", gun.devHoldable.InLeftHand, false);
        }
    }

    static async Awaitable Carrying()
    {
        Note("---- picking things up");
        Vector3 eye = new Vector3(0f, 1.6f, 0f);
        await Wait(.6f);
        float idle = Spread();
        var cube = Prop("Cube", new Vector3(0f, .25f, 2f), .5f, 20f);
        AimAt(eye, cube.position);
        await Wait(.3f);
        await Use();
        Expect(gun.Carrying && gun.ClawsOpen && gun.AnimationState == "pickup", "E picks the cube up and the claws open");
        await Wait(.6f);
        float open = Spread();
        Expect(open > idle * 1.1f, $"claws really are wider, {idle:F3} to {open:F3} m");
        for (int i = 0; i < 90; i++)
        {
            AimAt(eye, Vector3.Lerp(new Vector3(0f, .25f, 2f), new Vector3(1.2f, 1.7f, 3f), i / 60f));
            await Frames(1);
        }
        await Wait(.5f);
        Expect(gun.Carrying && cube.position.y > 1.3f && Mathf.Abs(Spread() - open) < .003f, $"it follows, and the claws stay open, cube at {cube.position:F2}");
        Shoot("pc_carry", camera.transform.position, camera.transform.position + camera.transform.forward, 70f);
        int fired = PhysNetworking.Sent.Count(s => s.action == "portalfire");
        await Fire(false);
        Expect(gun.Carrying && PhysNetworking.Sent.Count(s => s.action == "portalfire") == fired, "won't shoot with its hands full");
        await Use();
        Expect(!gun.Carrying && gun.AnimationState == "release", "E again lets go");
        await Wait(1.3f);
        Expect(gun.AnimationState == "idle" && Mathf.Abs(Spread() - idle) < .004f && cube.position.y < .4f, $"claws close back up ({Spread():F3}) and it falls");

        cube.mass = 200f;
        AimAt(eye, cube.position);
        await Wait(.3f);
        await Use();
        Expect(!gun.Carrying && gun.AnimationState == "fizzle", "200 kg is too much, it says no");
        await Wait(.8f);
        cube.mass = 20f;
        AimAt(eye, cube.position);
        await Wait(.2f);
        await Use();
        Expect(gun.Carrying, "back to 20 and it's fine");
        Object.Destroy(cube.gameObject);
        await Wait(.2f);
        Expect(!gun.Carrying && !gun.ClawsOpen, "if it's gone the claws shut");
    }

    static async Awaitable Through()
    {
        Note("---- going through");
        Vector3 eye = new Vector3(0f, 1.6f, 0f);
        AimAt(eye, new Vector3(-2f, 1.3f, 8f));
        await Fire(false);
        AimAt(new Vector3(2f, 1.6f, 3f), new Vector3(6f, 1.3f, 3f));
        await Fire(true);
        Expect(Faces(gun.PortalOf(true), Vector3.left), "orange on the side wall");
        var ball = Prop("Thrown", new Vector3(-2f, 1.4f, 6.5f), .3f, 5f);
        ball.useGravity = false;
        ball.linearVelocity = new Vector3(0f, 0f, 5f);
        await Wait(.7f);
        Expect(ball.position.x < 5.9f && ball.position.x > 0f && ball.linearVelocity.x < -4f, $"thrown in blue, comes out orange at {ball.position:F2} doing {ball.linearVelocity:F1}");
        Object.Destroy(ball.gameObject);

        var player = GTPlayer.Instance;
        player.TeleportTo(new Vector3(-2f, .4f, 6.8f), Quaternion.identity, false);
        await Wait(.1f);
        for (int i = 0; i < 60 && ComponentExtensions.Warps == 0; i++)
        {
            player.GetComponent<Rigidbody>().linearVelocity = Vector3.forward * 2f;
            await Frames(1);
        }
        Expect(ComponentExtensions.Warps == 1 && player.transform.position.x > 4f, $"and so do you, at {player.transform.position:F2}");
        player.SetPlayerVelocity(Vector3.zero);
        player.TeleportTo(Vector3.zero, Quaternion.identity, false);
        gun.ClearPortals();
        await Wait(.3f);
        Expect(!gun.PortalOf(false) && !gun.PortalOf(true) && Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).Length == 0, "R gets rid of both");
    }

    static async Awaitable Hands()
    {
        HEVSuit.IsDesktop = DesktopMouse.Active = false;
        var kinds = new List<string>();
        foreach (bool left in new[] { false, true })
        {
            string side = left ? "left" : "right";
            Note($"---- {side} hand");
            if (left)
            {
                // other hand on the gun, pull its trigger.
                Press("grip", true, true);
                gun.devHoldable.HasSupportGrip = true;
                Press("trigger", true, true);
                await Frames(2);
                Press("trigger", true, false);
                Press("grip", true, false);
                await Frames(2);
                aims[1] = new Pose(new Vector3(.3f, .95f, .2f), Quaternion.identity);
            }
            Vector3 from = new Vector3(left ? -.22f : .22f, 1.2f, .38f);
            AimAt(from, new Vector3(-1f, 1.6f, 8f));
            await Wait(.4f);
            Expect(gun.devHoldable.InLeftHand == left && gun.transform.IsChildOf(hands[left ? 0 : 1]), $"it's in the {side} hand");
            Expect(HandPoser.Requested(left), "and that hand's gripping it");
            Vector3 handle = gun.transform.Find("Model").TransformPoint(ImportPortalGun.Handle);
            float off = Vector3.Distance(handle, rigCentre(left).TransformPoint(ImportPortalGun.InHand(left)));
            Expect(off < .003f, $"handle's in the palm, {off * 1000f:F1} mm out");
            float astray = Vector3.Angle(gun.shootPoint.forward, new Vector3(-1f, 1.6f, 8f) - from);
            Expect(astray < 2f, $"points where the hand points, {astray:F1} degrees off");

            for (float until = Time.unscaledTime + .3f; Time.unscaledTime < until;) await Frames(1);   // fingers close in real time
            for (int finger = 1; finger <= 2; finger++)
            {
                var (around, gap, nearest) = Wrap(left, finger);
                Expect(around >= (finger == 1 ? 190 : 300) && gap < .006f && nearest > .0045f, $"{(finger == 1 ? "index" : "middle")} finger and palm touch {around} degrees of the handle, {gap * 1000f:F1} mm off it on average, {(nearest - .0062f) * 1000f:+0.0;-0.0} at the tightest");
            }

            // steady hand, moving gun: it has to follow without lagging.
            float worst = 0f;
            for (int i = 0; i < 30; i++)
            {
                AimAt(from + new Vector3(0f, i * .005f, 0f), new Vector3(-1f, 1.6f, 8f));
                await Frames(1);
                worst = Mathf.Max(worst, Vector3.Distance(gun.transform.Find("Model").TransformPoint(ImportPortalGun.Handle), rigCentre(left).TransformPoint(ImportPortalGun.InHand(left))));
            }
            Expect(worst < .003f, $"stays put in a moving hand, {worst * 1000f:F1} mm at worst");

            int fired = PhysNetworking.Sent.Count(s => s.action == "portalfire");
            foreach (string wrong in new[] { "trigger", "primary", "secondary" }) Press(wrong, !left, true);
            await Frames(3);
            foreach (string wrong in new[] { "trigger", "primary", "secondary" }) Press(wrong, !left, false);
            Expect(PhysNetworking.Sent.Count(s => s.action == "portalfire") == fired && !gun.Carrying, "the empty hand's buttons do nothing");

            GorillaTagger.Buzzed.Clear();
            AimAt(from, new Vector3(-1.5f, 1.6f, 8f));
            await Fire(false);
            AimAt(from, new Vector3(1.5f, 1.6f, 8f));
            await Fire(true);
            var (blue, orange) = (gun.PortalOf(false), gun.PortalOf(true));
            Expect(blue && orange && blue.Portal.OtherPortal == orange.Portal, "trigger's blue, primary's orange");
            Expect(GorillaTagger.Buzzed.Count > 0 && GorillaTagger.Buzzed.All(b => b == left), "only that controller buzzes");

            var cube = Prop("Cube " + side, new Vector3(0f, .25f, 1.6f), .4f, 15f);
            AimAt(from, cube.position);
            await Wait(.3f);
            await Use();
            Expect(gun.Carrying && gun.ClawsOpen, "secondary picks up");
            for (int i = 0; i < 50; i++) { AimAt(from, new Vector3(0f, .25f + i * .03f, 1.8f)); await Frames(1); }
            await Wait(.3f);
            Expect(cube.position.y > .8f, $"and lifts, cube at {cube.position:F2}");
            Shoot($"vr_{side}_carry", new Vector3(left ? -1.3f : 1.3f, 1.7f, -.5f), new Vector3(0f, 1.2f, .7f), 55f);
            await Use();
            Expect(!gun.Carrying && !gun.ClawsOpen, "and drops");
            Object.Destroy(cube.gameObject);
            await Wait(1.2f);

            AimAt(from, from + Vector3.forward);
            await Frames(3);
            Shoot($"vr_{side}", new Vector3(left ? -1.05f : 1.05f, 1.5f, .95f), new Vector3(left ? -.15f : .15f, 1.18f, .45f), 45f);
            Shoot($"vr_{side}_close", from + new Vector3(left ? -.5f : .5f, .2f, -.05f), from + new Vector3(0f, 0f, .08f), 45f);
            float inside = left ? 1f : -1f;
            Shoot($"vr_{side}_wrap", from + new Vector3(inside * .32f, -.16f, .1f), from + new Vector3(0f, .02f, .06f), 38f);
            Shoot($"vr_{side}_wrap_low", from + new Vector3(inside * .12f, -.34f, .08f), from + new Vector3(0f, .02f, .06f), 38f);
            Shoot($"vr_{side}_eyes", new Vector3(0f, 1.55f, .02f), from + new Vector3(0f, 0f, .35f), 75f);
            await Steady(left, from);

            AimAt(from, from + Vector3.forward * .01f + Vector3.up);
            await Frames(2);
            Press("secondary", left, true);
            await Wait(.9f);
            Press("secondary", left, false);
            await Wait(.3f);
            Expect(!gun.PortalOf(false) && !gun.PortalOf(true), "holding secondary clears them");
            await Wait(.6f);
        }

        Transform rigCentre(bool left) => left ? rig.leftHandTransform : rig.rightHandTransform;
    }

    // the second hand on the front. right handed is HEVSuit's, which has its own tests, left handed is ours.
    static async Awaitable Steady(bool left, Vector3 from)
    {
        int other = left ? 1 : 0;
        var was = aims[other];
        var shape = new WeaponGripGeometry(gun.transform);
        Vector3 under = gun.transform.TransformPoint(new Vector3(0f, -.036f, .5f));
        Expect(shape.TryGetPalm(under, .085f, .026f, out var palm), $"there's something to hold at the front, {Vector3.Distance(under, palm) * 100f:F1} cm off");
        if (!left) return;
        var grip = new LeftHeldGrip();
        aims[other] = new Pose(palm + Vector3.down * .02f, Quaternion.Euler(0f, 0f, 90f));
        await Frames(2);
        LateAction.Late = () => grip.Update(gun.devHoldable, rig, false);
        Press("grip", false, true);
        await Wait(.2f);
        Expect(grip.IsHeld && gun.devHoldable.HasSupportGrip, "right hand takes hold of the front");
        Vector3 before = gun.transform.forward;
        aims[other].position += new Vector3(.12f, .08f, 0f);
        await Wait(.3f);
        // the arms get posed again every frame, so look at it after the grip's had its go.
        Vector3 after = default;
        LateAction.Late += () => after = gun.transform.forward;
        await Frames(2);
        Expect(after.x > before.x + .1f && after.y > before.y + .05f, $"and steers it, {Vector3.Angle(before, after):F0} degrees");
        Press("grip", false, false);
        for (float until = Time.unscaledTime + .3f; Time.unscaledTime < until;) await Frames(1);   // this bit blends in real time
        Expect(!grip.IsHeld && !gun.devHoldable.HasSupportGrip && Vector3.Angle(before, after) < 1f, "letting go gives it back");
        LateAction.Late = null;
        grip.Clear();
        aims[other] = was;
        await Frames(2);
    }

    static async Awaitable SomebodyElse()
    {
        Note("---- somebody else's");
        var theirs = new GameObject("Remote").AddComponent<VRRig>();
        theirs.transform.position = new Vector3(2f, 1.2f, 0f);
        foreach (bool left in new[] { true, false })
        {
            var hand = new GameObject(left ? "L" : "R").transform;
            hand.SetParent(theirs.transform, false);
            hand.localPosition = new Vector3(left ? -.3f : .3f, 0f, .3f);
            if (left) theirs.leftHandTransform = hand; else theirs.rightHandTransform = hand;
        }
        var them = theirs.gameObject.AddComponent<GPhys.Types.Networking.GPhysNetworkPlayer>();
        them.ParentVRRig = theirs;
        var copy = Plugin.Instance.SpawnPortalGun(theirs.rightHandTransform).GetComponent<PortalGun>();
        copy.devHoldable.isMine = false;
        copy.devHoldable.owner = them;
        copy.devHoldable.OnSelect();

        PhysNetworking.Sent.Clear();
        Vector3 from = new Vector3(-.22f, 1.2f, .38f);
        AimAt(from, new Vector3(-1.5f, 1.6f, 8f));
        await Fire(false);
        AimAt(from, new Vector3(1.5f, 1.6f, 8f));
        await Fire(true);
        await Wait(4.2f);
        var sent = PhysNetworking.Sent.ToArray();
        Expect(sent.Count(s => s.action == "portalset") >= 2 && sent.Any(s => s.action == "portalhand" && s.payload == "1"), "keeps telling late people where things are");
        int said = PhysNetworking.Sent.Count;
        foreach (var (action, payload) in sent.Where(s => s.action != "portalset")) copy.ReplayAction(action, payload);
        await Wait(.8f);
        for (int i = 0; i < 2; i++)
        {
            var (mine, copied) = (gun.PortalOf(i == 1), copy.PortalOf(i == 1));
            Expect(copied && copied != mine && Vector3.Distance(mine.transform.position, copied.transform.position) < .001f, (i == 0 ? "blue" : "orange") + " lands in the same place for them");
        }
        Expect(copy.PortalOf(false).Portal.OtherPortal == copy.PortalOf(true).Portal && gun.PortalOf(false).Portal.OtherPortal == gun.PortalOf(true).Portal, "nobody's portals got crossed");
        Expect(copy.transform.IsChildOf(theirs.leftHandTransform), "and theirs is in the left hand too");
        copy.ReplayAction("portalclaws", "1");
        Expect(copy.ClawsOpen, "claws open for them");
        copy.ReplayAction("portalclaws", "0");

        var at = copy.PortalOf(false).transform.position;
        foreach (string junk in new[] { null, "", "0;1;2", "0;1;0;0;0;0;0;0;0;0;0", "0;1;NaN;0;0;0;0;1;0;1;0", "7;1;0;0;0;0;0;1;0;1;0", "0;1;0;0;0;0;0;1;0;0;1", "0;1;1e30;0;0;0;0;1;0;1;0" }) copy.ReplayAction("portalfire", junk);
        await Wait(.7f);
        Expect(copy.PortalOf(false).transform.position == at, "junk off the wire's ignored");
        Expect(PhysNetworking.Sent.Skip(said).All(s => s.action is "portalset" or "portalhand"), "a copy never talks back");

        var late = Plugin.Instance.SpawnPortalGun(theirs.rightHandTransform).GetComponent<PortalGun>();
        late.devHoldable.isMine = false;
        late.devHoldable.owner = them;
        late.devHoldable.OnSelect();
        foreach (var (action, payload) in sent.Where(s => s.action is "portalset" or "portalhand")) late.ReplayAction(action, payload);
        Expect(late.PortalOf(false) && late.PortalOf(true) && late.devHoldable.InLeftHand, "somebody who joined late gets all of it");
        copy.ReplayAction("portalclear", null);
        await Frames(2);
        Expect(!copy.PortalOf(false) && !copy.PortalOf(true) && gun.PortalOf(false), "clearing theirs leaves mine");
        Object.Destroy(copy.gameObject);
        Object.Destroy(late.gameObject);
        await Frames(2);
    }

    static async Awaitable PutAway()
    {
        Note("---- putting it away");
        gun.devHoldable.OnDeselect();
        await Frames(3);
        Expect(gun.PortalOf(false) && gun.PortalOf(true), "portals stay when you switch weapon");
        gun.devHoldable.OnSelect();
        await Frames(2);
        Expect(gun.AnimationState == "draw" && gun.transform.IsChildOf(hands[0]), "comes back out in the same hand");
        Object.Destroy(gun.gameObject);
        await Frames(3);
        Expect(Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).Length == 0, "no gun, no portals");
    }
}
