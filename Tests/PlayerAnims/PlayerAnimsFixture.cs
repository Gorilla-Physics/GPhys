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

// Runs the real GModPlayerAnimState + GModGorillaRetarget on the real Gorilla Tag player prefab, with GorillaIKMgr's arm maths,
// next to Garry's Mod's own player model playing the same thing. Writes contact sheets, a video and a pass/fail report.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.PlayerAnims;
using GPhys.Types.Studio;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class PlayerAnimsFixture
{
    const string Key = "PlayerAnimsFixture.Run", Prefabs = "Assets/BundledAssets/GPhys/Prefabs/";
    const int W = 360, H = 400;
    const float Neck = 1.12f, Dt = 1f / 30f;
    static Camera camera;
    static RenderTexture rt;
    static readonly StringBuilder report = new();
    static readonly List<string> failures = new();
    static int videoFrames;

    static void Expect(bool ok, string what) { report.AppendLine((ok ? "ok   " : "FAIL ") + what); if (!ok) failures.Add(what); }
    static void Note(string what) => report.AppendLine("     " + what);

    public static void ImportModel()
    {
        try
        {
            HL2ModelImporter.Import(Path.GetFullPath("kleiner.json"), "GModPlayer", "GModPlayer_P");
            string path = Prefabs + "GModPlayer_P.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            // VEC_HULL_MIN/MAX: a player stands on its origin, not hangs from it like the first npc this importer was for.
            var hull = root.GetComponent<BoxCollider>();
            hull.center = new Vector3(0f, 36f, 0f) * .019f;
            hull.size = new Vector3(32f, 72f, 32f) * .019f;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            // the template is the hunter's, and its warp ramp turns skin into an oil slick. StudioModel switches it off for people too.
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/BundledAssets/GPhys/Materials/GModPlayer" }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                mat.SetFloat("_WarpStrength", 0f);
                mat.SetFloat("_Phong_Enable", 0f);
                mat.SetFloat("_Smoothness", 0f);
                mat.SetTexture("_Phong_Warp_Texture", null);
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    public static void Run() { SessionState.SetBool(Key, true); EditorApplication.EnterPlaymode(); }

    [InitializeOnLoadMethod]
    static void Listen() => EditorApplication.playModeStateChanged += state =>
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
        SessionState.SetBool(Key, false);
        Check();
    };

    // GorillaIKMgr.IKJob, with the elbow twist full body tracking adds.
    sealed class Arm
    {
        static readonly Vector3 Upper = new(0f, .1454885f, -.02598158f), Fore = new(0f, .4061671f, 0f), HandLocal = new(0f, .3816895f, 0f);
        readonly Transform rig, shoulder, upper, lower, hand;
        internal readonly Transform target;
        readonly Quaternion initUpper, initLower;
        internal Transform UpperArm => upper;
        internal Transform Hand => hand;
        internal Transform Elbow => lower;
        internal float Miss;

        internal Arm(Transform root, string side)
        {
            rig = root.Find("rig");
            shoulder = rig.Find("body_pivot/shoulder." + side);
            upper = shoulder.Find("upper_arm." + side);
            lower = upper.Find("forearm." + side);
            hand = rig.Find("hand." + side);
            initUpper = upper.localRotation; initLower = lower.localRotation;
            target = root.GetComponentsInChildren<Transform>(true).First(t => t.name == (side == "L" ? "Left" : "Right") + " Hand IKTarget");
        }

        internal void Solve(Vector3 elbowDirection)
        {
            Vector3 goal = shoulder.InverseTransformPoint(target.position);
            Quaternion q = initUpper * initLower;
            Vector3 elbow = Upper + initUpper * Fore, wrist = elbow + q * HandLocal;
            float a = (Upper - elbow).magnitude, b = (elbow - wrist).magnitude, reach = Mathf.Clamp((goal - Upper).magnitude, .001f, a + b - .001f);
            Vector3 ac = (wrist - Upper).normalized, ab = (elbow - Upper).normalized, bc = (wrist - elbow).normalized, at = (goal - Upper).normalized;
            float Ang(Vector3 x, Vector3 y) => Mathf.Acos(Mathf.Clamp(Vector3.Dot(x, y), -1f, 1f));
            float acab = Ang(ac, ab), babc = Ang(-ab, bc), acat = Ang(ac, at);
            float acab1 = Mathf.Acos(Mathf.Clamp((b * b - a * a - reach * reach) / (-2f * a * reach), -1f, 1f));
            float babc1 = Mathf.Acos(Mathf.Clamp((reach * reach - a * a - b * b) / (-2f * a * b), -1f, 1f));
            Vector3 axis0 = Vector3.Cross(ac, ab).normalized, axis1 = Vector3.Cross(ac, at).normalized;
            var r0 = Quaternion.AngleAxis((acab1 - acab) * Mathf.Rad2Deg, Quaternion.Inverse(initUpper) * axis0);
            var r1 = Quaternion.AngleAxis((babc1 - babc) * Mathf.Rad2Deg, Quaternion.Inverse(q) * axis0);
            var r2 = Quaternion.AngleAxis(acat * Mathf.Rad2Deg, Quaternion.Inverse(initUpper) * axis1);
            var arm = initUpper * r2 * r0;
            Vector3 bentTo = Vector3.Cross(at, (arm * Fore).normalized).normalized, wanted = Vector3.Cross(at, elbowDirection.normalized).normalized;
            upper.localRotation = Quaternion.AngleAxis(Vector3.SignedAngle(bentTo, wanted, at), at) * arm;
            lower.localRotation = initLower * r1;
            hand.position = lower.TransformPoint(HandLocal);
            hand.rotation = target.rotation;
            Miss = Vector3.Distance(hand.position, target.position);
        }
    }

    static Transform gorilla, headTarget, headBone, kleiner;
    static Arm left, right;
    static Transform[] humanBones;
    static int[] humanFrom;
    static GModPlayerAnimState state, human;
    static readonly GModGorillaRetarget retarget = new();
    static GModHold hold = GModHold.Empty;
    static GameObject gun;
    static HLVRWeaponBase hlvr;
    static Vector3 bodyPosition;
    static Quaternion headRotation;
    static float worst, worstChest, worstElbow;
    static Transform humanLeft, humanRight, bodyBone;
    static Quaternion bodyRest;

    static GModFistsView fistsView;

    static void Pose(in GModPlayerAnimState.Input input, float weight = 1f)
    {
        GModFistsView.Pose viewArms = default;
        bool hasView = fistsView != null && fistsView.Evaluate(Dt, 80f, out viewArms);
        var view = Quaternion.Euler(input.eyePitch, input.eyeYaw, 0f);
        state.Update(input, Dt);
        human.Update(input, Dt);
        state.Evaluate(out var steady, out var pose);
        human.Evaluate(out _, out _);

        // what PostTick leaves behind: body turned to the camera, head on the view.
        gorilla.SetPositionAndRotation(bodyPosition, Quaternion.Euler(0f, input.eyeYaw, 0f));
        headTarget.rotation = view;
        retarget.Apply(new GModGorillaRetarget.Rig
        {
            root = gorilla, leftUpperArm = left.UpperArm, rightUpperArm = right.UpperArm, leftTarget = left.target, rightTarget = right.target,
            headBodyOffset = Vector3.zero, scale = 1f, bodyBone = bodyBone, bodyRest = bodyRest,
        }, steady, pose, Quaternion.Euler(0f, state.FeetYaw, 0f), view, new GModGorillaRetarget.Grip
        {
            armed = hold != GModHold.Empty, aims = hold.aims, twoHanded = hold.twoHanded, hasSupport = hold.hasSupport, support = new Pose(hold.support.position + (hold.pumps && hlvr ? Vector3.down * (hlvr.RackValue * hlvr.RackTravelWorld) : Vector3.zero), hold.support.rotation), shoulder = hold.shoulder, reloading = state.Reloading,
            hasView = hasView, eye = Eye, viewArms = viewArms,
        }, 1, weight, Dt);
        headTarget.rotation = view;
        left.Solve(retarget.LeftElbow); right.Solve(retarget.RightElbow);
        headBone.rotation = view;
        foreach (var (arm, shoulder, elbow, wrist) in new[] { (left, pose.leftShoulder, pose.leftElbow, pose.left.position), (right, pose.rightShoulder, pose.rightElbow, pose.right.position) })
        {
            Quaternion stand = Quaternion.Euler(0f, state.FeetYaw, 0f);
            Vector3 his0 = stand * Vector3.ProjectOnPlane(elbow - shoulder, wrist - shoulder), reach = arm.Hand.position - arm.UpperArm.position;
            Vector3 mine0 = Vector3.ProjectOnPlane(arm.Elbow.position - arm.UpperArm.position, reach);
            if (his0.magnitude < .03f || mine0.magnitude < .03f) continue;
            worstElbow = Mathf.Max(worstElbow, Vector3.Angle(Quaternion.FromToRotation(stand * (wrist - shoulder), reach) * his0, mine0));
        }
        worst = Mathf.Max(worst, left.Miss, right.Miss);

        var feet = Quaternion.Euler(0f, human.FeetYaw, 0f);
        kleiner.SetPositionAndRotation(new Vector3(bodyPosition.x + 1.3f, 0f, bodyPosition.z), feet);
        for (int i = 0; i < humanBones.Length; i++)
            if (humanFrom[i] >= 0)
                humanBones[i].SetPositionAndRotation(kleiner.position + feet * human.ModelPositions[humanFrom[i]], feet * human.ModelRotations[humanFrom[i]]);
        // clavicles shrug, so compare which way the shoulders face, not the exact line.
        Vector3 mine = Vector3.ProjectOnPlane(right.UpperArm.position - left.UpperArm.position, Vector3.up), his = Vector3.ProjectOnPlane(humanRight.position - humanLeft.position, Vector3.up);
        worstChest = Mathf.Max(worstChest, Vector3.Angle(mine, his));
        bool fists = hold == GModHold.Known["Fists"];
        var empty = fists ? GModHold.Fist : GModHold.EmptyHand(input.velocity, input.onGround && !input.ducking && !input.noclip);
        foreach (bool l in new[] { true, false })
        {
            bool armed = hold != GModHold.Empty && !fists;
            HandPoser.Request(l, l ? armed && hold.twoHanded ? hlvr ? hlvr.SupportCurl : FingerCurl.Cradle : empty
                : armed ? hold.aims ? FingerCurl.GunGrip : FingerCurl.Handle : empty);
        }
    }

    static Color32[] Shoot(float yaw, float pitch = 8f)
    {
        Vector3 at = new(.62f, .95f, 0f);
        camera.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        camera.transform.position = at - camera.transform.forward * 4.1f;
        return Grab();
    }

    // roughly where the game keeps the headset. the face is on a mirror only layer for its owner.
    static Color32[] ShootEyes()
    {
        var face = headBone.GetComponentsInChildren<Renderer>().Where(x => x.enabled).ToArray();
        foreach (var x in face) x.enabled = false;
        kleiner.gameObject.SetActive(false);
        float fov = camera.fieldOfView, near = camera.nearClipPlane;
        camera.fieldOfView = 80f;
        camera.nearClipPlane = .01f;
        camera.transform.SetPositionAndRotation(headBone.position + headTarget.rotation * new Vector3(0f, .1f, .1f), headTarget.rotation);
        var px = Grab();
        camera.fieldOfView = fov;
        camera.nearClipPlane = near;
        kleiner.gameObject.SetActive(true);
        foreach (var x in face) x.enabled = true;
        return px;
    }

    static readonly ThirdPersonView thirdPerson = new();
    static Vector3 Eye => headBone.position + headTarget.rotation * new Vector3(0f, .1f, .1f);

    static void Follow(float distance = 1.9f)
    {
        Physics.SyncTransforms();
        thirdPerson.Update(Eye, headTarget.rotation, distance, false, 1f, 1, 1, t => gun && t.IsChildOf(gun.transform) || t.IsChildOf(gorilla), Dt);
    }

    static Color32[] ShootThird()
    {
        kleiner.gameObject.SetActive(false);
        float fov = camera.fieldOfView;
        camera.fieldOfView = 70f;
        camera.transform.SetPositionAndRotation(thirdPerson.Pose.position, thirdPerson.Pose.rotation);
        var px = Grab();
        camera.fieldOfView = fov;
        kleiner.gameObject.SetActive(true);
        return px;
    }

    // walls, corners and whether the thing you look at stays in the middle of the screen.
    static void CheckThirdPerson()
    {
        var wall = Box(new Vector3(0f, 1.5f, -1.4f), new Vector3(6f, 3f, .2f), Color.gray);
        var target = Box(new Vector3(0f, Eye.y, 5.5f), Vector3.one, Color.red);
        thirdPerson.Reset();
        for (int i = 0; i < 60; i++) Follow();
        Expect(thirdPerson.Fits && thirdPerson.Pose.position.z > -1.3f && !Physics.CheckSphere(thirdPerson.Pose.position, .1f, 1), "third person stays out of the wall behind you");
        Vector3 seen = Quaternion.Inverse(thirdPerson.Pose.rotation) * (new Vector3(Eye.x, Eye.y, 5f) - thirdPerson.Pose.position);
        Expect(Vector3.Angle(seen, Vector3.forward) < .5f, $"what you look at is in the middle of the screen ({Vector3.Angle(seen, Vector3.forward):F2} deg off)");
        wall.transform.position = new Vector3(0f, 1.5f, -.45f);
        Follow();
        Expect(!thirdPerson.Fits, "back against the wall it gives up and uses your eyes");
        Object.DestroyImmediate(wall);
        for (int i = 0; i < 90; i++) Follow();
        Expect(thirdPerson.Fits && Vector3.Distance(thirdPerson.Pose.position, Eye) > 1.9f, "third person drifts back out in the open");
        Object.DestroyImmediate(target);
        thirdPerson.Reset();
    }

    static Color32[] Grab()
    {
        camera.targetTexture = rt;
        camera.Render();
        RenderTexture.active = rt;
        var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        RenderTexture.active = null;
        var px = t.GetPixels32();
        Object.Destroy(t);
        return px;
    }

    static void SaveSheet(string name, List<Color32[]> tiles, int columns)
    {
        int rows = (tiles.Count + columns - 1) / columns, w = rt.width, h = rt.height;
        var sheet = new Texture2D(w * columns, h * rows, TextureFormat.RGB24, false);
        for (int i = 0; i < tiles.Count; i++) sheet.SetPixels32(i % columns * w, (rows - 1 - i / columns) * h, w, h, tiles[i]);
        File.WriteAllBytes("Sheets/" + name + ".png", sheet.EncodeToPNG());
        Object.Destroy(sheet);
    }

    static readonly (string name, float yaw)[] Views = { ("front", 170f), ("side", 245f) };

    delegate void Drive(ref GModPlayerAnimState.Input input, int frame);

    static async Awaitable Scene(string name, int frames, int[] shots, Drive drive, bool video = true, int warm = 20)
    {
        state.Reset(); human.Reset(); retarget.Reset(); worstChest = 0f;
        var tiles = Views.Select(_ => new List<Color32[]>()).ToArray();
        var eyes = new List<Color32[]>();
        var third = new List<Color32[]>();
        thirdPerson.Reset();
        worstElbow = 0f;
        for (int f = -warm; f < frames; f++)
        {
            var input = new GModPlayerAnimState.Input { onGround = true, holdType = hold.type };
            drive(ref input, f);
            Pose(input);
            await Awaitable.NextFrameAsync();
            if (f < 0) continue;
            int s = Array.IndexOf(shots, f);
            Follow();
            if (s >= 0) eyes.Add(ShootEyes());
            if (s >= 0) third.Add(ShootThird());
            if (s >= 0) for (int v = 0; v < Views.Length; v++) tiles[v].Add(Shoot(Views[v].yaw));
            if (!video) continue;
            var px = Environment.GetEnvironmentVariable("GPHYS_VIEW") == "third" ? ShootThird() : Shoot(Views[0].yaw);
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            t.SetPixels32(px);
            File.WriteAllBytes($"AnimFrames/f{videoFrames++:D5}.jpg", t.EncodeToJPG(92));
            Object.Destroy(t);
        }
        Expect(worstChest < 40f, $"{name}: chest faces the same way as kleiner's (worst {worstChest:F0} deg)");
        Note($"{name}: elbows at most {worstElbow:F0} deg off kleiner's");
        SaveSheet(name, tiles.SelectMany(t => t).Concat(eyes).Concat(third).ToList(), shots.Length);
    }

    static Transform FindDeep(Transform t, string n) => t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n);

    static async Awaitable Equip(string type, string prefab)
    {
        if (gun) Object.DestroyImmediate(gun);
        hlvr = null;
        hold = GModHold.Empty;
        if (type == null) return;
        hold = GModHold.Known[type];
        gun = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + prefab + ".prefab"));
        var script = typeof(HLVRWeaponBase).Assembly.GetType("GPhys.Types.Objects." + type);
        if (script != null) hlvr = gun.AddComponent(script) as HLVRWeaponBase;
        if (gun.GetComponent<GWeapon>() is { } w && w)
        {
            w.shootPoint = FindDeep(gun.transform, "muzzle") ?? gun.transform;
            w.audioSource = gun.GetComponent<AudioSource>() ?? gun.AddComponent<AudioSource>();
        }
        if (hlvr is RocketLauncher rpg) (rpg.launchPoint, rpg.rocketType, rpg.rocketPrefab) = (rpg.shootPoint, RocketType.Normal, AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "RocketProjectile_P.prefab"));
        var holdable = gun.AddComponent<GPhysHoldable>();
        holdable.Setup(new[] { new GPhysHoldable.HoldPoint { point = FindDeep(gun.transform, type == "GravGun" ? "HoldPointHEV" : "HoldPoint") } },
            FindDeep(right.Hand, "CenterHand"));
        gun.transform.localPosition += hold.seat;
        holdable.OnSelect();
        for (int i = 0; i < 8; i++)
        {
            Pose(new GModPlayerAnimState.Input { onGround = true, holdType = hold.type });
            await Awaitable.NextFrameAsync();
        }
        if (hlvr && hold.twoHanded)
        {
            Pose on = hlvr.SupportHandPose(true, 1f);
            var inverse = Quaternion.Inverse(right.Hand.rotation);
            var seen = new Pose(inverse * (on.position - right.Hand.position), inverse * on.rotation);
            Vector3 e = seen.rotation.eulerAngles;
            Note($"SUPPORT {type} new Vector3({seen.position.x:F3}f, {seen.position.y:F3}f, {seen.position.z:F3}f), Quaternion.Euler({e.x:F1}f, {e.y:F1}f, {e.z:F1}f)");
            Expect(hold.hasSupport && (hold.support.position - seen.position).magnitude < .02f && Quaternion.Angle(hold.support.rotation, seen.rotation) < 5f, type + "'s stored off hand still fits the gun");
        }
    }

    // weapon_shotgun.cpp without hands: shoot, wait for the fire anim, pump, wait for that, and again for as long as you hold it.
    static async Awaitable CheckPump()
    {
        GPhys.Types.HEVSuit.IsDesktop = true;
        await Equip("Shotgun", "Shotgun_P");
        HLVRAmmo.Take(HLVRAmmoKind.Buckshot, 999);
        async Awaitable<List<float>> Hold(float seconds)
        {
            var shots = new List<float>();
            int before = hlvr.GetCurrentAmmo();
            for (float end = Time.time + seconds; Time.time < end;)
            {
                await Awaitable.NextFrameAsync();
                if (hlvr.GetCurrentAmmo() < before) shots.Add(Time.time);
                before = hlvr.GetCurrentAmmo();
            }
            return shots;
        }
        DesktopMouse.Attack = true;
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
        DesktopMouse.Attack = false;
        int loaded = hlvr.GetCurrentAmmo();
        await Hold(1f);
        Expect(!((Shotgun)hlvr).pumpNeeded && hlvr.GetCurrentAmmo() == 5 && loaded == 5, $"the shotgun pumps itself after a shot ({hlvr.GetCurrentAmmo()} left)");
        Expect(hlvr.RackValue == 0f, "and the pump goes back forward");
        DesktopMouse.Attack = true;
        var held = await Hold(2.2f);
        DesktopMouse.Attack = false;
        float gap = held.Count > 1 ? (held[^1] - held[0]) / (held.Count - 1) : 0f;
        Expect(held.Count == 3 && Mathf.Abs(gap - .867f) < .08f, $"holding fire keeps shooting every {gap:F2} s, hl2 takes 0.87 ({held.Count} shots)");
        await Awaitable.NextFrameAsync();
        // put away half way through a pump.
        for (int f = 0; f < 200 && hlvr.RackValue < .3f; f++) await Awaitable.NextFrameAsync();
        int left = hlvr.GetCurrentAmmo();
        gun.SetActive(false);
        await Awaitable.NextFrameAsync();
        gun.SetActive(true);
        await Hold(1.2f);
        Expect(!((Shotgun)hlvr).pumpNeeded && hlvr.RackValue == 0f && hlvr.GetCurrentAmmo() >= left, $"put away mid pump it finishes when it's back out ({left} -> {hlvr.GetCurrentAmmo()})");
        DesktopMouse.Attack = true;
        await Hold(3f);
        DesktopMouse.Attack = false;
        Expect(hlvr.GetCurrentAmmo() == 0, $"empties the tube ({hlvr.GetCurrentAmmo()} left)");
        // vr still has hands.
        GPhys.Types.HEVSuit.IsDesktop = false;
        await Equip("Shotgun", "Shotgun_P");
        DesktopMouse.Attack = true;
        await Hold(.1f);
        DesktopMouse.Attack = false;
        await Hold(1.2f);
        Expect(((Shotgun)hlvr).pumpNeeded, "in vr you still pump it yourself");
        await Equip(null, null);
    }

    static Color32[] Hud(string crosshair, QuickInfo quick, int w, int h, int crop)
    {
        var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture.active = target;
        GL.Clear(true, true, new Color(.12f, .14f, .16f));
        DesktopHud.Paint(w, h, crosshair, quick, null, null, null);
        var t = new Texture2D(crop, crop, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect((w - crop) / 2, (h - crop) / 2, crop, crop), 0, 0);
        RenderTexture.active = null;
        var pixels = t.GetPixels32();
        Object.Destroy(t); Object.Destroy(target);
        return pixels;
    }

    static int Lit(Color32[] p, int size, int x0, int x1, Func<Color32, bool> match)
    {
        int n = 0;
        for (int i = 0; i < p.Length; i++) if (i % size >= x0 && i % size < x1 && match(p[i])) n++;
        return n;
    }

    // the real loadout, read out of the source because the rest of that file needs the whole suit.
    static void CheckCrosshairs()
    {
        var loadout = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText("loadout.txt"), "\\(\\d, \"([^\"]+)\", (?:\"\\w+\"|null), \"(x_\\w+)\"").Select(m => (name: m.Groups[1].Value, shape: m.Groups[2].Value)).ToArray();
        Expect(loadout.Length == 17, $"every weapon says which crosshair it wants ({loadout.Length})");
        const int S = 96;
        bool Bright(Color32 c) => c.r > 230 && c.g is > 180 and < 225 && c.b < 100;
        var seen = new Dictionary<string, Color32[]>();
        Directory.CreateDirectory("Sheets/crosshairs");
        void Save(string file, Color32[] p, int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGB24, false);
            t.SetPixels32(p); t.Apply();
            File.WriteAllBytes($"Sheets/crosshairs/{file}.png", t.EncodeToPNG());
            Object.Destroy(t);
        }
        foreach (string shape in loadout.Select(l => l.shape).Distinct())
        {
            var p = Hud(shape, null, 1920, 1080, S);
            int left = 0, right = 0, n = 0;
            for (int i = 0; i < p.Length; i++) if (Bright(p[i])) { n++; if (i % S < S / 2) left++; else right++; }
            Expect(n > 5 && left > 0 && right > 0, $"{shape} is there, sharp and in the middle ({n} pixels)");
            var big = Hud(shape, null, 3840, 2160, S);
            Expect(big.Count(Bright) == n * 4, $"{shape} is exactly twice the size at 4k");
            Expect(seen.Values.All(o => !o.SequenceEqual(p)), shape + " looks like no other");
            seen[shape] = p;
        }
        string Of(string gun) => loadout.First(l => l.name.StartsWith(gun)).shape;
        Expect(new[] { "9MM", ".357", "SMG", "OVERWATCH", "SHOTGUN", "CROSSBOW", "RPG" }.Select(Of).Distinct().Count() == 7, "no two guns share a crosshair");

        var q = new QuickInfo();
        void Run(int ammo, int clip, float health, float seconds, ref float now)
        {
            for (float t = 0f; t < seconds; t += Dt) q.Think(true, ammo, clip, health, 100f, now += Dt, Dt);
        }
        float time = 100f;
        Run(30, 30, 100f, .6f, ref time);
        Expect(q.Alpha > .99f, "switching guns lights the brackets up");
        var full = Hud("x_dots", q, 1920, 1080, S);
        Save("full", full, S);
        Run(15, 30, 100f, .6f, ref time);
        var half = Hud("x_dots", q, 1920, 1080, S);
        Save("half", half, S);
        int health = 0, top = 0, bottom = 0;
        for (int i = 0; i < full.Length; i++)
            if (!full[i].Equals(half[i])) { if (i % S < S / 2) health++; else if (i / S >= S / 2) top++; else bottom++; }
        Expect(health == 0 && top > 10 && bottom == 0, $"half a clip empties the top half of the right one and nothing else ({health}, {top}, {bottom})");
        Expect(!q.LowAmmo, "half a clip isn't low");
        Run(7, 30, 100f, .6f, ref time);
        var low = Hud("x_dots", q, 1920, 1080, S);
        Save("low", low, S);
        Expect(q.LowAmmo && Lit(low, S, S / 2 + 8, S, c => c.r > 100 && c.g < 90) > 10, "a quarter left goes red");
        Run(1, 1, 100f, 1f, ref time);
        Expect(!q.LowAmmo, "one rocket is all of them");
        Run(0, 0, 20f, .6f, ref time);
        var hurt = Hud("x_dots", q, 1920, 1080, S);
        Save("hurt", hurt, S);
        Expect(!q.LowAmmo && Lit(hurt, S, 0, S / 2 - 8, c => c.r > 100 && c.g < 90) > 5, "low health goes red on the left, and a crowbar never runs out");
        Run(0, 0, 20f, 4f, ref time);
        Expect(q.Alpha < .26f, "and they dim when nothing's happening");
        q.Think(false, 0, 0, 100f, 100f, time, Dt);
        Expect(Hud("x_dot", q, 1920, 1080, S).SequenceEqual(Hud("x_dot", null, 1920, 1080, S)), "no brackets with empty hands");
        int k = 0;
        foreach (var (name, shape) in loadout)
        {
            var info = new QuickInfo();
            for (int i = 0; i < 30; i++) info.Think(name != "HANDS", 20, System.Text.RegularExpressions.Regex.IsMatch(name, "PISTOL|MAGNUM|SMG|OVERWATCH|SHOTGUN") ? 30 : 0, 100f, 100f, 1f, Dt);
            Save($"gun{k++:00}_{shape}_{System.Text.RegularExpressions.Regex.Replace(name.Split('\\')[0], "[^A-Z0-9 ]", "")}", Hud(shape, info, 1920, 1080, S), S);
        }
    }

    static void CheckHud()
    {
        CheckCrosshairs();
        foreach (var (w, h) in new[] { (1920, 1080), (1280, 720) })
        {
            var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            DesktopHud.Paint(w, h, "x_dots", null, "Spawning", "Explosive Barrel", "Left click: spawn it\nShift + wheel: change what you spawn\nRight click: next tool\nShift + right click: previous tool");
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            Color32 dot = t.GetPixel(w / 2, h / 2);
            Expect(dot.r > 240 && dot.g is > 195 and < 220 && dot.b < 90, $"crosshair is in the middle at {w}x{h} ({dot})");
            File.WriteAllBytes($"Sheets/hud_{h}.png", t.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.Destroy(t); Object.Destroy(target);
        }
    }

    // the gun hand from the side, above and behind, flat on. the red stick is where it should point.
    static void CloseUp(string name)
    {
        var tiles = new List<Color32[]>();
        kleiner.gameObject.SetActive(false);
        bool flat = camera.orthographic;
        foreach (var s in gorilla.GetComponentsInChildren<SkinnedMeshRenderer>()) s.updateWhenOffscreen = true;
        float size = camera.orthographicSize;
        Transform h = right.Hand;
        var stick = Box(h.TransformPoint(.04f, .085f, .05f) + h.up * .4f, new Vector3(.004f, .8f, .004f), Color.red);
        stick.transform.rotation = h.rotation;
        camera.orthographic = true;
        camera.orthographicSize = .3f;
        Vector3 middle = h.position + h.up * .15f;
        foreach (var (from, up) in new[] { (h.right, h.forward), (-h.right, h.forward), (h.forward, h.up), (-h.up, h.forward) })
        {
            camera.transform.SetPositionAndRotation(middle + from * 2f, Quaternion.LookRotation(-from, up));
            tiles.Add(Grab());
        }
        camera.orthographic = flat;
        camera.orthographicSize = size;
        kleiner.gameObject.SetActive(true);
        Object.DestroyImmediate(stick);
        SaveSheet("hold_" + name, tiles, 2);
    }

    // a few flat pictures of the shouldered rifle, and where its parts are around the body.
    static async Awaitable SniperPose()
    {
        for (int f = 0; f < 40; f++)
        {
            Pose(new GModPlayerAnimState.Input { onGround = true, holdType = hold.type });
            await Awaitable.NextFrameAsync();
        }
        CloseUp("SniperRifle");
        kleiner.gameObject.SetActive(false);
        var tiles = new List<Color32[]>();
        foreach (var (yaw, pitch) in new[] { (270f, 0f), (90f, 0f), (215f, 10f), (325f, 25f) })
        {
            camera.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            camera.transform.position = new Vector3(0f, 1.15f, .35f) - camera.transform.forward * 3.4f;
            tiles.Add(Grab());
        }
        kleiner.gameObject.SetActive(true);
        SaveSheet("sniper_pose", tiles, 2);
        Vector3 In(Vector3 p) => Quaternion.Inverse(headTarget.rotation) * (p - right.UpperArm.position);
        string At(string part) => $"{part} {In(FindDeep(gun.transform, part).position):F3}";
        Vector3 butt = In(gun.transform.TransformPoint(new Vector3(0f, .09f, -.22f) * hlvr.Size));
        Expect(new Vector2(butt.x, butt.y).magnitude < .08f && butt.z is > 0f and < .13f, $"the stock is on the right shoulder ({butt:F2})");
        Transform pump = FindDeep(gun.transform, "foregrip");
        float Gap() => Vector3.Distance(left.Hand.position, pump.position);
        float before = Gap(), worstGap = 0f, travel = 0f;
        Vector3 handWas = In(left.Hand.position);
        int gap = 0;
        hlvr.Shoot(false);
        for (int f = 0; f < 45; f++)
        {
            Pose(new GModPlayerAnimState.Input { onGround = true, holdType = hold.type });
            await Awaitable.NextFrameAsync();
            travel = Mathf.Max(travel, Vector3.Distance(handWas, In(left.Hand.position)));
            worstGap = Mathf.Max(worstGap, Mathf.Abs(Gap() - before));
            if (hlvr.RackValue > .95f && gap++ == 0) CloseUp("SniperPump");
        }
        Expect(travel > .06f && worstGap < .03f, $"the off hand works the pump ({travel * 100f:F1} cm, at most {worstGap * 100f:F1} cm off it)");
        Note($"SNIPER from the right shoulder: hand {In(right.Hand.position):F3}, butt {butt:F3}, eye {In(Eye):F3}, left shoulder {In(left.UpperArm.position):F3}, left hand {In(left.Hand.position):F3}, " +
            string.Join(", ", new[] { "grip", "foregrip", "muzzle", "eye", "reloadpoint" }.Select(At)));
    }

    // press r and wait, for every gun: full from empty, nothing lost on the way, and nothing lost when it's put away half way.
    static async Awaitable CheckReloads()
    {
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        GPhys.Types.HEVSuit.IsDesktop = true;
        foreach (var (type, prefab) in new[] { ("Pistol", "Pistol_P"), ("Revolver", "Revolver_P"), ("AR2", "AR2_P"), ("SMG", "SMG_P"), ("Shotgun", "Shotgun_P"), ("Crossbow", "Crossbow_P"), ("SniperRifle", "SniperRifle_P"), ("RocketLauncher", "RocketLauncher_P") })
        {
            await Equip(type, prefab);
            var kind = (HLVRAmmoKind)typeof(HLVRWeaponBase).GetProperty("PocketKind", any).GetValue(hlvr);
            int clip = (int)typeof(HLVRWeaponBase).GetProperty("ClipSize", any).GetValue(hlvr);
            void Reserve(int n) { HLVRAmmo.Take(kind, 999); HLVRAmmo.Give(kind, n); }
            async Awaitable<float> Press()
            {
                hlvr.StartQuickReload();
                float t = 0f;
                while (hlvr.IsReloading() && t < 15f) { t += Dt; await Awaitable.NextFrameAsync(); }
                return t;
            }
            async Awaitable Fire(int shots)
            {
                for (int i = 0; i < shots && hlvr.GetCurrentAmmo() > 0; i++)
                {
                    int before = hlvr.GetCurrentAmmo();
                    for (int f = 0; f < 60 && hlvr.GetCurrentAmmo() == before; f++)
                    {
                        hlvr.Shoot(false);
                        await Awaitable.NextFrameAsync();
                    }
                    if (type == "Shotgun" && hlvr.GetCurrentAmmo() < before && before > 1) { Reserve(0); await Press(); }
                }
            }
            Reserve(HLVRAmmo.Max(kind));
            await Press();
            int full = hlvr.GetCurrentAmmo();
            Expect(full >= clip, $"{type} is full after a reload ({full} of {clip})");
            await Fire(full + 2);
            int left = hlvr.GetCurrentAmmo();
            Reserve(HLVRAmmo.Max(kind));
            int total = left + HLVRAmmo.Count(kind);
            float took = await Press();
            Expect(left == 0 && hlvr.GetCurrentAmmo() >= clip, $"{type} went {left} -> {hlvr.GetCurrentAmmo()} in {took:F1} s");
            Expect(hlvr.GetCurrentAmmo() + HLVRAmmo.Count(kind) == total, $"{type} reload keeps every round ({total})");
            int loaded = hlvr.GetCurrentAmmo();
            await Fire(1);
            Expect(hlvr.GetCurrentAmmo() == loaded - 1, $"{type} fires straight after");
            Reserve(1);
            total = hlvr.GetCurrentAmmo() + 1;
            hlvr.StartQuickReload();
            for (int f = 0; f < 6; f++) await Awaitable.NextFrameAsync();
            gun.SetActive(false);
            await Awaitable.NextFrameAsync();
            gun.SetActive(true);
            Expect(!hlvr.IsReloading() && hlvr.GetCurrentAmmo() + HLVRAmmo.Count(kind) == total, $"{type} put away mid reload keeps every round ({hlvr.GetCurrentAmmo()} + {HLVRAmmo.Count(kind)} of {total})");
            Reserve(HLVRAmmo.Max(kind));
            await Press();
            Expect(hlvr.GetCurrentAmmo() >= clip, $"{type} still reloads after that ({hlvr.GetCurrentAmmo()})");
            Reserve(0);
            await Press();
            Expect(hlvr.GetCurrentAmmo() >= clip, $"{type} with no spare ammo leaves the gun alone");
        }
        await Equip(null, null);
        GPhys.Types.HEVSuit.IsDesktop = false;
    }

    static async Awaitable CheckFists()
    {
        var go = new GameObject("Fists");
        var grip = new GameObject("HoldPoint").transform;
        grip.SetParent(go.transform, false);
        var holdable = go.AddComponent<GPhysHoldable>();
        var fists = go.AddComponent<Fists>();
        holdable.Setup(new[] { new GPhysHoldable.HoldPoint { point = grip } }, FindDeep(right.Hand, "CenterHand"));
        holdable.OnSelect();
        await Awaitable.NextFrameAsync();
        Vector3 eye = new(0f, 5f, 0f);
        var victim = Box(eye + Vector3.forward * 1.1f, Vector3.one * .6f, Color.red);
        victim.name = "victim";
        victim.AddComponent<Houndeye>();
        ShootLibrary.Damage.Clear();
        void Punch(bool r) { fists.PrimaryAttack(r); fists.DealDamage(eye, Vector3.forward, Vector3.right, 48f * .019f); }
        Physics.SyncTransforms();
        Punch(false); Punch(true);
        Expect(fists.Combo == 2, "two punches in a row make a combo");
        Punch(false);
        Expect(fists.Combo == 0 && fists.RightHand, "the third is an uppercut");
        var hurt = ShootLibrary.Damage.Select(d => float.Parse(d.Split(' ')[1])).ToArray();
        Expect(hurt.Length == 3 && hurt[0] is >= 8 and <= 12 && hurt[1] is >= 8 and <= 12 && hurt[2] is >= 12 and <= 24, "damage is gmod's (" + string.Join(", ", hurt) + ")");
        victim.transform.position += Vector3.forward * .6f;
        Physics.SyncTransforms();
        Punch(false);
        Expect(ShootLibrary.Damage.Count == 3, "48 units and no further");
        Object.DestroyImmediate(victim);
        var crate = Box(eye + Vector3.forward * .9f, Vector3.one * .5f, Color.yellow);
        var body = crate.AddComponent<Rigidbody>();
        body.mass = 20f; body.useGravity = false;
        Physics.SyncTransforms();
        Punch(false);
        await Awaitable.FixedUpdateAsync(); await Awaitable.FixedUpdateAsync();
        Expect(body.linearVelocity.z is > 1.2f and < 1.6f, $"props get shoved at 80 units a second ({body.linearVelocity.z:F2} m/s)");
        Object.DestroyImmediate(crate);
        Object.DestroyImmediate(go);
    }

    static void CheckMenu()
    {
        using (var f = File.OpenRead("weapon_select.bin")) WeaponSelectPack.Read(f);
        foreach (var clip in new[] { "throw", "wpn_select", "wpn_moveselect", "wpn_hudoff", "wpn_denyselect", "body_medium_impact_hard1", "body_medium_impact_hard6" })
            Expect(WeaponSelectPack.Clip(clip) is { length: > .02f }, "sound " + clip);
        var menu = new WeaponSelection();
        void Add(int slot, string text, string icon, bool scripted = false) =>
            menu.weapons.Add(new WeaponSelection.Weapon { slot = slot, position = menu.weapons.Count(w => w.slot == slot), text = text, icon = icon, scripted = scripted });
        Add(0, "CROWBAR", "c"); Add(0, "ZERO-POINT ENERGY GUN\n(GRAVITY GUN)", "m"); Add(0, "PHYSICS GUN", "h"); Add(0, "FISTS", "swep", true); Add(0, "HANDS", null);
        Add(1, "9MM PISTOL", "d"); Add(1, ".357 MAGNUM", "e"); Add(2, "SMG\n(SUBMACHINE GUN)", "a"); Add(2, "OVERWATCH STANDARD ISSUE\n(PULSE-RIFLE)", "l");
        Add(3, "SHOTGUN", "b"); Add(3, "CROSSBOW", "g"); Add(4, "RPG\n(ROCKET PROPELLED GRENADE)", "i"); Add(5, "TOOL GUN", "tool", true); Add(5, "PHEROPOD\n(BUGBAIT)", "j");
        float now = 10f;
        menu.SelectWeaponSlot(1, now); Expect(menu.Selected.icon == "d", "2 opens on the pistol");
        menu.SelectWeaponSlot(1, now); Expect(menu.Selected.icon == "e", "2 again is the 357");
        menu.SelectWeaponSlot(1, now); Expect(menu.Selected.icon == "d", "and wraps around");
        menu.Cycle(false, null, now); Expect(menu.Selected.text == "HANDS", "wheel up goes back a slot");
        menu.Cycle(true, null, now); menu.Cycle(true, null, now); menu.Cycle(true, null, now); Expect(menu.Selected.icon == "a", "wheel down goes on");
        menu.HideSelection();
        menu.Cycle(true, menu.weapons.Last(), now); Expect(menu.Selected.icon == "c", "wheel wraps from the last to the first");
        menu.HideSelection();
        menu.Cycle(false, menu.weapons[0], now); Expect(menu.Selected.icon == "j", "and from the first to the last");
        for (float t = 0f; t < 1.2f; t += Dt) menu.Think(now + t);
        Expect(menu.IsInSelectionMode, "still up after 1.2 s");
        menu.Think(now + 1.3f); Expect(!menu.IsInSelectionMode, "gone after 1.25 s");

        foreach (var (w, h) in new[] { (1920, 1080), (2560, 1440), (1280, 720) })
            foreach (int slot in new[] { 0, 2, 5 })
            {
                var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                camera.fieldOfView = 70f;
                camera.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, 3.4f), Quaternion.Euler(3f, 180f, 0f));
                camera.targetTexture = target;
                camera.Render();
                menu.HideSelection();
                menu.SelectWeaponSlot(slot, now);
                if (slot == 0) menu.SelectWeaponSlot(slot, now);
                menu.Think(now); menu.Think(now + .2f);
                RenderTexture.active = target;
                menu.Paint(w, h, now);
                var t = new Texture2D(w, h, TextureFormat.RGB24, false);
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes($"Sheets/menu_{h}_{slot + 1}.png", t.EncodeToPNG());
                camera.targetTexture = null;
                Object.Destroy(t);
                target.Release();
            }
        camera.fieldOfView = 34f;
    }

    static GameObject Box(Vector3 pos, Vector3 size, Color c)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.position = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
        return g;
    }

    static async void Check()
    {
        int exit = 1;
        try
        {
            Time.captureFramerate = 30;
            foreach (var d in new[] { "Sheets", "AnimFrames" }) { if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d); }
            rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.42f, .5f, .58f);
            camera.fieldOfView = 34f;
            camera.nearClipPlane = .05f;
            camera.enabled = false;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 2.2f;
            sun.transform.rotation = Quaternion.Euler(45, 160, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(1.1f, 1.1f, 1.15f);
            Box(new Vector3(0, -.05f, 0), new Vector3(14, .1f, 14), new Color(.45f, .43f, .38f));
            ControllerInputPoller.instance = new GameObject("Input").AddComponent<ControllerInputPoller>();
            Plugin.Instance = new GameObject("Plugin").AddComponent<Plugin>();

            GorillaTagger.Instance = new GameObject("GorillaTagger").AddComponent<GorillaTagger>();
            GorillaTagger.Instance.offlineVRRig = VRRig.LocalRig = GorillaTagger.Instance.gameObject.AddComponent<VRRig>();
            GorillaLocomotion.GTPlayer.Instance = GorillaTagger.Instance.gameObject.AddComponent<GorillaLocomotion.GTPlayer>();
            GorillaLocomotion.GTPlayer.Instance.headCollider = new GameObject("Head").AddComponent<SphereCollider>();
            GorillaLocomotion.GTPlayer.Instance.headCollider.enabled = false;

            var rig = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GorillaTag/Prefabs/Gorilla Player Networked.prefab"));
            foreach (var b in rig.GetComponentsInChildren<Behaviour>(true)) if (b) b.enabled = false;
            foreach (var c in rig.GetComponentsInChildren<Collider>(true)) if (c) c.enabled = false;
            foreach (var rb in rig.GetComponentsInChildren<Rigidbody>(true)) if (rb) rb.isKinematic = true;
            rig.AddComponent<FingerDriver>();
            gorilla = rig.transform;
            left = new Arm(gorilla, "L"); right = new Arm(gorilla, "R");
            headTarget = gorilla.Find("VR Constraints/Head Constraint");
            headBone = gorilla.Find("rig/head") ?? FindDeep(gorilla, "head");
            Note($"rig at {gorilla.Find("rig").localPosition:F3}, body_pivot {gorilla.InverseTransformPoint(gorilla.Find("rig/body_pivot").position):F3}, head bone {headBone.name} {gorilla.InverseTransformPoint(headBone.position):F3}, shoulder R {gorilla.InverseTransformPoint(right.UpperArm.position):F3}");
            // the prefab has a cosmetic orbiting it.
            foreach (var r in rig.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is SkinnedMeshRenderer) continue;
                Note($"extra {r.GetType().Name} {r.transform.parent.name}/{r.name}");
                if (!r.name.ToLowerInvariant().Contains("face")) r.enabled = false;
            }
            foreach (var r in rig.GetComponentsInChildren<Renderer>()) if (r.enabled && r is SkinnedMeshRenderer) Note($"skin {r.name} {r.sharedMaterial?.name}");
            // the prefab's own origin is on the floor. the game hangs the rig from the neck.
            float drop = gorilla.InverseTransformPoint(headBone.position).y;
            if (drop > 1f) foreach (Transform t in gorilla) t.localPosition += Vector3.down * drop;
            bodyPosition = new Vector3(0f, Neck, 0f);

            GModPlayerAnimState Load(bool whole)
            {
                using var f = File.OpenRead("gmod_player_anims.bin");
                return new GModPlayerAnimState(GModPlayerAnimState.Load(f, whole));
            }
            state = Load(false); human = Load(true);
            kleiner = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "GModPlayer_P.prefab")).transform;
            foreach (var c in kleiner.GetComponentsInChildren<Collider>()) c.enabled = false;
            kleiner.GetComponentInChildren<Animator>().enabled = false;
            var skin = kleiner.GetComponentInChildren<SkinnedMeshRenderer>();
            humanBones = skin.bones;
            bodyBone = gorilla.Find("rig/body_pivot");
            bodyRest = bodyBone.localRotation;
            humanLeft = humanBones.First(b => b.name.EndsWith("L_UpperArm")); humanRight = humanBones.First(b => b.name.EndsWith("R_UpperArm"));
            StudioAnimLibrary names;
            using (var f = File.OpenRead("gmod_player_anims.bin")) names = GModPlayerAnimState.Load(f, true);
            humanFrom = humanBones.Select(b => names.LookupBone(b.name)).ToArray();
            Note("kleiner bones without animation: " + string.Join(", ", humanBones.Where((b, i) => humanFrom[i] < 0).Select(b => b.name)));

            Pose(new GModPlayerAnimState.Input { onGround = true, holdType = "" });
            await Awaitable.NextFrameAsync();
            camera.fieldOfView = 12f;
            Vector3 face = humanBones.First(b => b.name.EndsWith("Head1")).position + Vector3.up * .05f;
            camera.transform.SetPositionAndRotation(face + new Vector3(.6f, 0f, 2f), Quaternion.LookRotation(new Vector3(-.6f, 0f, -2f)));
            SaveSheet("face", new List<Color32[]> { Grab() }, 1);
            camera.fieldOfView = 34f;

            CheckThirdPerson();
            string only = Environment.GetEnvironmentVariable("GPHYS_ONLY") ?? "";
            if (only == "" || only == "rules")
            {
                await CheckPump();
                await CheckReloads();
                await CheckFists();
                CheckMenu();
                CheckHud();
            }
            Vector3 Fwd(float speed, float yaw = 0f) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * speed;
            if (only == "" || only == "move")
            {
                await Scene("idle", 60, new[] { 0, 30 }, (ref GModPlayerAnimState.Input i, int f) => { });
                await Scene("walk", 45, new[] { 0, 6, 12, 18 }, (ref GModPlayerAnimState.Input i, int f) => i.velocity = Fwd(2.2f));
                await Scene("run", 45, new[] { 0, 4, 8, 12 }, (ref GModPlayerAnimState.Input i, int f) => i.velocity = Fwd(4.5f));
                await Scene("strafe", 40, new[] { 0, 5, 20, 25 }, (ref GModPlayerAnimState.Input i, int f) => i.velocity = Fwd(4.5f, f < 14 ? 90f : -90f));
                await Scene("back", 30, new[] { 0, 6, 12 }, (ref GModPlayerAnimState.Input i, int f) => i.velocity = Fwd(3.5f, 180f));
                await Scene("crouch", 60, new[] { 10, 36, 44, 52 }, (ref GModPlayerAnimState.Input i, int f) => { i.ducking = true; if (f > 25) i.velocity = Fwd(1.5f); });
                await Scene("jump", 50, new[] { 2, 8, 16, 26, 32, 40 }, (ref GModPlayerAnimState.Input i, int f) =>
                {
                    i.onGround = f < 0 || f > 24;
                    i.velocity = Fwd(3f) + Vector3.up * (i.onGround ? 0f : 4f - 9.8f * f * Dt);
                    bodyPosition.y = Neck + (i.onGround ? 0f : Mathf.Max(0f, 4f * f * Dt - 4.9f * f * Dt * f * Dt));
                });
                bodyPosition.y = Neck;
                await Scene("look", 80, new[] { 10, 25, 45, 60, 75 }, (ref GModPlayerAnimState.Input i, int f) =>
                {
                    i.eyePitch = f < 20 ? 50f : f < 35 ? -50f : 0f;
                    i.eyeYaw = f < 35 ? 0f : Mathf.Min(120f, (f - 35) * 4f);
                });
                await Scene("noclip_swim_drive", 90, new[] { 10, 20, 45, 55, 75 }, (ref GModPlayerAnimState.Input i, int f) =>
                {
                    if (f < 30) { i.noclip = true; i.onGround = false; i.velocity = Fwd(6f); }
                    else if (f < 60) { i.swimming = true; i.onGround = false; i.velocity = Fwd(2f); }
                    else { i.driving = true; i.seat = "drive_jeep"; }
                });
            }
            if (only == "" || only == "fists")
            {
                hold = GModHold.Known["Fists"];
                using (var f = File.OpenRead("weapon_select.bin")) WeaponSelectPack.Read(f);
                void Both(Action<GModPlayerAnimState> what) { what(state); what(human); }
                await Scene("fists", 130, new[] { 0, 13, 16, 22, 43, 46, 52, 75, 110, 120 }, (ref GModPlayerAnimState.Input i, int f) =>
                {
                    if (f == 10) Both(s => s.Punch(false));
                    if (f == 40) Both(s => s.Punch(true));
                    if (f == 100) Both(s => s.Punch(false));
                    if (f is > 65 and < 90) i.eyePitch = 30f;
                    if (f > 95) i.velocity = Fwd(4.5f);
                });
                fistsView = new GModFistsView();
                fistsView.Deploy();
                await Scene("fists_view", 130, new[] { 0, 15, 17, 19, 26, 44, 48, 74, 77, 81, 110, 120 }, (ref GModPlayerAnimState.Input i, int f) =>
                {
                    if (f == 10) { Both(s => s.Punch(false)); fistsView.Punch("fists_left"); }
                    if (f == 40) { Both(s => s.Punch(true)); fistsView.Punch("fists_right"); }
                    if (f == 66) { Both(s => s.Punch(true)); fistsView.Punch("fists_uppercut"); }
                    if (f > 95) i.velocity = Fwd(4.5f);
                    if (f > 115) i.eyePitch = 35f;
                }, warm: 0);
                fistsView = null;
                hold = GModHold.Empty;
            }
            if (only == "" || only == "guns")
                foreach (var (type, prefab) in new[] { ("ToolGun", "ToolGun_P"), ("Pistol", "Pistol_P"), ("Revolver", "Revolver_P"), ("AR2", "AR2_P"), ("SMG", "SMG_P"), ("Shotgun", "Shotgun_P"),
                    ("Crossbow", "Crossbow_P"), ("SniperRifle", "SniperRifle_P"), ("RocketLauncher", "RocketLauncher_P"), ("GravGun", "GravGun_P"), ("Crowbar", "Crowbar_P") }.Where(g => (Environment.GetEnvironmentVariable("GPHYS_GUN") ?? "") is var one && (one == "" || one == g.Item1)))
                {
                    GPhys.Types.HEVSuit.IsDesktop = type == "SniperRifle";
                    await Equip(type, prefab);
                    worst = 0f;
                    float aimError = 0f;
                    await Scene("gun_" + type, 150, new[] { 0, 14, 20, 35, 62, 66, 85, 100, 140 }, (ref GModPlayerAnimState.Input i, int f) =>
                    {
                        if (f is > 5 and <= 15) i.eyePitch = 45f;
                        else if (f is > 15 and <= 25) i.eyePitch = -45f;
                        else if (f is > 25 and <= 40) i.eyeYaw = Mathf.Min(40f, (f - 25) * 6f);
                        else if (f > 40 && f <= 55) i.eyeYaw = 40f * (1f - (f - 40) / 15f);
                        if (f == 60) { state.Attack(hold.type); human.Attack(hold.type); }
                        if (f == 74) { state.Reload(hold.type); human.Reload(hold.type); }
                        if (f > 125) i.velocity = Fwd(4.5f);
                        if (f is 14 or 20 or 35 or 58 && hold.aims)
                            aimError = Mathf.Max(aimError, Vector3.Angle(right.Hand.up, Quaternion.Euler(0, 0, 0) * (headBone.rotation * Vector3.forward)));
                    });
                    if (type == "SniperRifle") await SniperPose();
                    if (hold.aims) Expect(aimError < 12f, $"{type} points where the player looks (worst {aimError:F1} deg)");
                    Expect(worst < .02f, $"{type}: hands stay on the arms (worst {worst * 100f:F1} cm)");
                }
            if (only == "hold")
                foreach (var (type, prefab) in new[] { ("ToolGun", "ToolGun_P"), ("Pistol", "Pistol_P"), ("Crowbar", "Crowbar_P") })
                {
                    await Equip(type, prefab);
                    for (int f = 0; f < 30; f++)
                    {
                        Pose(new GModPlayerAnimState.Input { onGround = true, holdType = hold.type });
                        await Awaitable.NextFrameAsync();
                        Grab();
                    }
                    CloseUp(type);
                }
            Expect(failures.Count == 0, "everything");
            exit = failures.Count == 0 ? 0 : 1;
        }
        catch (Exception e) { report.AppendLine("FAIL " + e); Debug.LogException(e); }
        File.WriteAllText("anims-report.txt", report.ToString());
        File.WriteAllText("anims-frames.txt", videoFrames.ToString());
        EditorApplication.Exit(exit);
    }
}
