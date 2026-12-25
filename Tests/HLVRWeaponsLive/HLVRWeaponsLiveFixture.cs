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

// Holds, reloads and fires the real HL:VR weapons (HLVRWeaponBase.cs, HLVRReload.cs, Pistol/Shotgun/Crossbow/
// RocketLauncher/Crowbar.cs, GPhysHoldable.cs, HL2FXLibrary.cs) with scripted hands, the way a player does in VR, and
// records Videos/HLVRWeaponsLive.mp4 with a pass/fail report. Checks what was reported broken: guns too small and out
// of position next to the tool gun, held ammo falling, ammo hard to grab, slide and pump hard to pull, crossbow not
// shooting, no muzzle flashes, RPG laser from the hand, crowbar hitting its own player.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class HLVRWeaponsLiveFixture
{
    const string Key = "HLVRWeaponsLiveFixture.Run";
    const int W = 640, H = 400;
    const string Prefabs = "Assets/BundledAssets/GPhys/Prefabs/";
    static Camera camera;
    static Texture2D pixels;
    static int frames;
    static string error, label = "";
    static readonly StringBuilder report = new(), trace = new();
    static readonly List<string> failures = new();
    static ControllerInputPoller input;
    static Transform head, rightHand, leftHand, player;
    static Transform look;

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
        Debug.Log("[weapons live] " + line);
        if (!ok) failures.Add(what);
    }

    static void Note(string what) { report.AppendLine("     " + what); Debug.Log("[weapons live] " + what); }

    static async Awaitable Step(int count = 1, Action each = null)
    {
        for (int i = 0; i < count; i++)
        {
            await Awaitable.NextFrameAsync();
            if (error != null) throw new Exception(error);
            each?.Invoke();
            holdEach?.Invoke();
            fxPeak = Math.Max(fxPeak, FxCount());
            var w = HLVRWeaponBase.Current;
            var held = HLVRHands.HeldItem;
            trace.AppendLine($"{frames,5} {label,-26} R {rightHand.position:F2} L {leftHand.position:F2} lgrip {input.leftGrab} trig {input.rightControllerIndexFloat:F0} " +
                (w ? $"{w.GetType().Name} loaded {w.GetCurrentAmmo()} rack {w.RackValue:F2} " : "") +
                (held ? $"held {held.kind} at {held.transform.position:F3} body {(held.GetComponent<Rigidbody>() is var rb && rb ? (rb.isKinematic ? "kin" : "dyn") : "-")}" : "") +
                $" holdingRack {HLVRHands.HoldingRack}");
            if (look)
            {
                Vector3 at = look.position;
                camera.transform.rotation = Quaternion.Slerp(camera.transform.rotation, Quaternion.LookRotation(at - camera.transform.position), .3f);
            }
            Snap();
        }
    }

    static void Snap()
    {
        camera.Render();
        RenderTexture.active = camera.targetTexture;
        pixels.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        RenderTexture.active = null;
        File.WriteAllBytes("LiveFrames/f" + frames++.ToString("D5") + ".png", pixels.EncodeToPNG());
    }

    static async Awaitable Seconds(float s, Action each = null) => await Step(Mathf.Max(1, Mathf.RoundToInt(s * 30)), each);

    static async Awaitable Move(Transform hand, Vector3 to, float seconds, Quaternion? rot = null, Action each = null)
    {
        Vector3 from = hand.position;
        Quaternion r0 = hand.rotation, r1 = rot ?? hand.rotation;
        int n = Mathf.Max(1, Mathf.RoundToInt(seconds * 30));
        for (int i = 1; i <= n; i++)
        {
            float t = Mathf.SmoothStep(0, 1, i / (float)n);
            hand.SetPositionAndRotation(Vector3.Lerp(from, to, t), Quaternion.Slerp(r0, r1, t));
            await Step(1, each);
        }
    }

    static async Awaitable Trigger()
    {
        input.rightControllerIndexFloat = 1f;
        await Step(2);
        input.rightControllerIndexFloat = 0f;
        await Step(6);
    }

    static GameObject Sphere(Transform parent, float size, Color c, bool collider)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.transform.SetParent(parent, false);
        g.transform.localScale = Vector3.one * size;
        g.GetComponent<Renderer>().sharedMaterial = Mat(c);
        if (!collider) Object.Destroy(g.GetComponent<Collider>());
        return g;
    }

    static Material Mat(Color c) => new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };

    static GameObject Box(Vector3 pos, Vector3 size, Color c)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.position = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = Mat(c);
        return g;
    }

    static Transform FindDeep(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform c in t) { var f = FindDeep(c, n); if (f) return f; }
        return null;
    }

    static T Field<T>(object o, string name, Type declaring = null)
    {
        var f = (declaring ?? o.GetType()).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        return f == null ? default : (T)f.GetValue(o);
    }

    static Quaternion AimHand(Vector3 forward) => Quaternion.LookRotation(Vector3.up, forward);

    static T Equip<T>(string prefab, Transform parent = null) where T : MonoBehaviour
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + prefab + ".prefab");
        Expect(asset, prefab + " loads");
        var go = Object.Instantiate(asset);
        var comp = go.AddComponent<T>();
        if (comp is HLVRWeaponBase hw && untunedSeat)
        {
            var seat = hw.DefaultTuning;
            seat.gunMove = seat.gunTurn = Vector3.zero;
            HLVRWeaponBase.Tuning[typeof(T).Name] = seat;
        }
        if (comp is GWeapon gw)
        {
            gw.shootPoint = FindDeep(go.transform, "muzzle") ?? go.transform;
            gw.audioSource = go.GetComponent<AudioSource>() ?? go.AddComponent<AudioSource>();
        }
        if (comp is RocketLauncher rl)
        {
            rl.launchPoint = rl.shootPoint;
            rl.rocketType = RocketType.Normal;
            rl.rocketPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "RocketProjectile_P.prefab");
        }
        if (comp is Crowbar) go.layer = 18;
        var holdable = go.AddComponent<GPhysHoldable>();
        holdable.Setup(new[] { new GPhysHoldable.HoldPoint { point = FindDeep(go.transform, "HoldPoint") } }, parent ? parent : rightHand);
        holdable.OnSelect();
        return comp;
    }

    internal static bool untunedSeat = true;

    static void Unequip(MonoBehaviour w)
    {
        if (!w) return;
        w.GetComponent<GPhysHoldable>()?.OnDeselect();
        Object.Destroy(w.gameObject);
    }

    static Bounds RendererBounds(GameObject g)
    {
        var rs = g.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is LineRenderer) && !(r is ParticleSystemRenderer)).ToArray();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static int fxPeak;
    static int FxCount()
    {
        if (!HL2FXLibrary.Ready) return -1;
        var fx = HL2FXLibrary.Instance;
        int n = 0;
        foreach (var name in new[] { "particles", "lights", "fxQuads" })
            if (typeof(HL2FXLibrary).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(fx) is System.Collections.ICollection c) n += c.Count;
        return n;
    }

    internal static void BuildWorld()
    {
        camera = new GameObject("Camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.42f, .5f, .58f);
        camera.fieldOfView = 50;
        camera.nearClipPlane = .02f;
        camera.targetTexture = new RenderTexture(W, H, 24);
        pixels = new Texture2D(W, H, TextureFormat.RGB24, false);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.6f;
        sun.transform.rotation = Quaternion.Euler(45, 150, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.6f, .6f, .65f);
        Box(new Vector3(0, -.05f, 3), new Vector3(12, .1f, 16), new Color(.4f, .38f, .34f));
        var wall = Box(new Vector3(0, 1.5f, 9), new Vector3(12, 3, .3f), new Color(.55f, .55f, .5f));
        wall.name = "Wall";

        input = new GameObject("Input").AddComponent<ControllerInputPoller>();
        ControllerInputPoller.instance = input;
        var gt = new GameObject("GTPlayer").AddComponent<GTPlayer>();
        GTPlayer.Instance = gt;
        player = gt.transform;
        head = new GameObject("Head").transform;
        head.SetParent(player, false);
        head.position = new Vector3(0, 1.6f, 0);
        gt.headCollider = Sphere(head, .25f, new Color(.4f, .3f, .22f), true).GetComponent<Collider>();
        var bodyGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        bodyGo.name = "Body";
        bodyGo.transform.SetParent(player, false);
        bodyGo.transform.position = new Vector3(0, 1.05f, -.05f);
        bodyGo.transform.localScale = new Vector3(.5f, .45f, .4f);
        bodyGo.GetComponent<Renderer>().sharedMaterial = Mat(new Color(.35f, .26f, .2f));
        gt.bodyCollider = bodyGo.GetComponent<Collider>();
        gt.headCollider = head.gameObject.AddComponent<SphereCollider>();
        ((SphereCollider)gt.headCollider).radius = .1f;

        var tagger = new GameObject("GorillaTagger").AddComponent<GorillaTagger>();
        GorillaTagger.Instance = tagger;
        var rig = new GameObject("OfflineRig").AddComponent<VRRig>();
        tagger.offlineVRRig = rig;
        VRRig.LocalRig = rig;
        rightHand = new GameObject("RightHand").transform;
        leftHand = new GameObject("LeftHand").transform;
        rightHand.SetParent(rig.transform, false);
        leftHand.SetParent(rig.transform, false);
        Sphere(rightHand, .07f, new Color(.3f, .22f, .17f), true);
        Sphere(leftHand, .07f, new Color(.3f, .22f, .17f), true);
        rig.rightHandTransform = tagger.rightHandTransform = rightHand;
        rig.leftHandTransform = tagger.leftHandTransform = leftHand;
        tagger.bodyCollider = gt.bodyCollider;
        Plugin.Instance = new GameObject("Plugin").AddComponent<Plugin>();
        HL2FXLibrary.LoadMaterials(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "HL2FX.prefab"));
        Expect(HL2FXLibrary.Ready, "HL2 effect materials load");
        HLVRAmmo.FillAll();
    }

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

            BuildWorld();

            var only = Environment.GetEnvironmentVariable("GPHYS_ONLY");

            if (only == "revolver") { RestPose(); await RevolverScene(); }
            else if (only == "rpg") await RocketScene();
            else if (only == "crowbar") await CrowbarScene();
            else if (only == "sniper") { await RealHandScene(); await SniperScene(); await ScopeScene(); }
            else await RealHandScene();
            if (only != "sniper" && only != "realhand" && only != "revolver" && only != "rpg" && only != "crowbar")
            {
            RestPose();
            await HoldScene();
            await PistolScene();
            await RevolverScene();
            await ShotgunScene();
            await CrossbowScene();
            await SniperScene();
            await ScopeScene();
            await RocketScene();
            await CrowbarScene();
            }

            Note("sounds: " + string.Join(", ", GSounds.Played.GroupBy(s => s).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count())));
            Note("weapon actions: " + string.Join(", ", GPhys.PhysNetwork.PhysNetworking.Actions.GroupBy(s => s).Select(g => g.Key + "x" + g.Count())));
            var logs = GPhys.Log.Lines.Where(l => l.StartsWith("warn") || l.StartsWith("error")).ToList();
            Expect(logs.Count == 0, "no warnings/errors from weapon code" + (logs.Count > 0 ? ": " + string.Join(" | ", logs.Distinct().Take(6)) : ""));

            File.WriteAllText("live-frames.txt", frames.ToString());
            File.WriteAllText("live-trace.txt", trace.ToString());
            File.WriteAllText("live-report.txt", report.ToString());
            Debug.Log(failures.Count == 0 ? "HLVR weapons live fixture passed" : "HLVR weapons live fixture FAILED: " + string.Join("; ", failures));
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

    static readonly Vector3 RightRest = new Vector3(.22f, 1.25f, .38f), LeftRest = new Vector3(-.25f, 1.15f, .3f);

    static void RestPose()
    {
        rightHand.SetPositionAndRotation(RightRest, AimHand(Vector3.forward));
        leftHand.SetPositionAndRotation(LeftRest, Quaternion.LookRotation(Vector3.up, Vector3.forward));
        input.leftGrab = input.rightGrab = false;
        input.rightControllerIndexFloat = 0;
        input.rightControllerSecondaryButton = false;
    }


    static Vector3 Pca(List<Vector3> pts, out Vector3 mean)
    {
        mean = Vector3.zero; foreach (var p in pts) mean += p; mean /= Mathf.Max(1, pts.Count);
        float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
        foreach (var q in pts) { var d = q - mean; xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z; yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z; }
        Vector3 v = new Vector3(1, .3f, .2f);
        for (int i = 0; i < 60; i++) v = new Vector3(xx * v.x + xy * v.y + xz * v.z, xy * v.x + yy * v.y + yz * v.z, xz * v.x + yz * v.y + zz * v.z).normalized;
        return v;
    }

    static List<Vector3> WorldVerts(GameObject g, Func<Renderer, bool> keep = null)
    {
        var list = new List<Vector3>();
        foreach (var r in g.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is LineRenderer || r is ParticleSystemRenderer || (keep != null && !keep(r))) continue;
            Mesh m = null; bool baked = false;
            if (r is SkinnedMeshRenderer sk) { m = new Mesh(); sk.BakeMesh(m, true); baked = true; }
            else if (r.TryGetComponent<MeshFilter>(out var mf)) m = mf.sharedMesh;
            if (!m || !m.isReadable) continue;
            var M = r.transform.localToWorldMatrix;
            foreach (var v in m.vertices) list.Add(M.MultiplyPoint3x4(v));
            if (baked) Object.Destroy(m);
        }
        return list;
    }

    static (Vector3 barrel, Vector3 top, Vector3 mid, float length) Axes(GameObject g, Transform hand)
    {
        var pts = WorldVerts(g).Select(v => hand.InverseTransformPoint(v)).ToList();
        Vector3 axis = Pca(pts, out var mean);
        float lo = pts.Min(p => Vector3.Dot(p - mean, axis)), hi = pts.Max(p => Vector3.Dot(p - mean, axis));
        if (Mathf.Abs(Vector3.Dot(-mean, axis) - lo) > Mathf.Abs(Vector3.Dot(-mean, axis) - hi)) { axis = -axis; (lo, hi) = (-hi, -lo); }
        Vector3 toHand = Vector3.ProjectOnPlane(-mean, axis);
        return (axis, -toHand.normalized, mean, hi - lo);
    }

    static string V(Vector3 v) => $"({v.x:F3}, {v.y:F3}, {v.z:F3})";

    static async Awaitable RealHandScene()
    {
        Note("---- real Gorilla Tag hand (Gorilla Player Networked, hand.R/CenterHand)");
        var rigAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GorillaTag/Prefabs/Gorilla Player Networked.prefab");
        Expect(rigAsset, "the real Gorilla Tag rig prefab loads");
        if (!rigAsset) return;
        var rig = Object.Instantiate(rigAsset, new Vector3(4f, 0f, 0f), Quaternion.identity);
        foreach (var b in rig.GetComponentsInChildren<Behaviour>(true)) if (b && !(b is Camera)) b.enabled = false;
        foreach (var c in rig.GetComponentsInChildren<Collider>(true)) if (c) c.enabled = false;
        foreach (var rb in rig.GetComponentsInChildren<Rigidbody>(true)) if (rb) rb.isKinematic = true;
        foreach (var cam in rig.GetComponentsInChildren<Camera>(true)) if (cam) cam.enabled = false;
        rig.AddComponent<FingerDriver>();
        var hand = rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "CenterHand" && t.parent && t.parent.name == "hand.R");
        var handBone = hand ? hand.parent : null;
        Note("hand.R bones: " + string.Join(", ", rig.GetComponentsInChildren<Transform>(true).Where(t => t.name == "hand.R").Select(t => t.parent.name + "/hand.R")) +
             "; CenterHand under " + string.Join(", ", rig.GetComponentsInChildren<Transform>(true).Where(t => t.name == "CenterHand").Select(t => t.parent.name)));
        Expect(hand, "the rig has hand.R/CenterHand");
        if (!hand) return;
        Note($"CenterHand lossy scale {V(hand.lossyScale)}, local {V(hand.localScale)}");

        var handVerts = new List<Vector3>();
        foreach (var sk in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!sk.sharedMesh || !sk.sharedMesh.isReadable || sk.bones == null) continue;
            var under = sk.bones.Select(bn => bn && (bn == handBone || bn.IsChildOf(handBone))).ToArray();
            if (!under.Any(u => u)) continue;
            var m = new Mesh(); sk.BakeMesh(m, true);
            var bw = sk.sharedMesh.boneWeights; var vs = m.vertices; var M = sk.transform.localToWorldMatrix;
            for (int i = 0; i < vs.Length && i < bw.Length; i++)
            {
                float w = (under[bw[i].boneIndex0] ? bw[i].weight0 : 0) + (under[bw[i].boneIndex1] ? bw[i].weight1 : 0) +
                          (under[bw[i].boneIndex2] ? bw[i].weight2 : 0) + (under[bw[i].boneIndex3] ? bw[i].weight3 : 0);
                if (w > .5f) handVerts.Add(hand.InverseTransformPoint(M.MultiplyPoint3x4(vs[i])));
            }
            Object.Destroy(m);
            Note($"hand mesh from {sk.name}: {handVerts.Count} vertices");
        }
        Vector3 handMin = Vector3.zero, handMax = Vector3.zero, handMid = Vector3.zero;
        if (handVerts.Count > 0)
        {
            handMin = new Vector3(handVerts.Min(v => v.x), handVerts.Min(v => v.y), handVerts.Min(v => v.z));
            handMax = new Vector3(handVerts.Max(v => v.x), handVerts.Max(v => v.y), handVerts.Max(v => v.z));
            handMid = (handMin + handMax) * .5f;
            Note($"gorilla hand mesh in CenterHand: {V(handMin)} .. {V(handMax)}, middle {V(handMid)}");
        }
        foreach (var n in new[] { "palm.01.R", "palm.02.R", "thumb.01.R", "f_index.01.R" })
        { var t = FindDeep(handBone, n); if (t) Note($"  {n} at {V(hand.InverseTransformPoint(t.position))}"); }
        var handL = rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "CenterHand" && t.parent && t.parent.name == "hand.L");
        if (handL)
        {
            Note($"CenterHand.L local pos {V(handL.localPosition)} rot {V(handL.localEulerAngles)} scale {V(handL.localScale)}; hand.L lossy {V(handL.parent.lossyScale)}; CenterHand.R local pos {V(hand.localPosition)} rot {V(hand.localEulerAngles)}");
            foreach (var n in new[] { "palm.01.L", "palm.02.L", "thumb.01.L", "thumb.02.L", "f_index.01.L", "f_index.03.L", "f_middle.01.L", "f_middle.03.L" })
            { var t = FindDeep(handL.parent, n); if (t) Note($"  {n} at {V(handL.InverseTransformPoint(t.position))}"); }
            foreach (var n in new[] { "thumb.02.R", "f_index.03.R", "f_middle.01.R", "f_middle.03.R" })
            { var t = FindDeep(handBone, n); if (t) Note($"  {n} at {V(hand.InverseTransformPoint(t.position))}"); }
        }

        var refs = new Dictionary<string, (Vector3 barrel, Vector3 top, Vector3 mid, float length)>();
        Vector3 toolAim = Vector3.up, toolTop = Vector3.forward, toolHandle = Vector3.zero;
        foreach (var refName in new[] { "ToolGun_P", "GravGun_P" })
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + refName + ".prefab");
            if (!asset) continue;
            var g = Object.Instantiate(asset);
            var h = g.AddComponent<GPhysHoldable>();
            h.Setup(new[] { new GPhysHoldable.HoldPoint { point = FindDeep(g.transform, refName == "GravGun_P" ? "HoldPointHEV" : "HoldPoint") } }, hand);
            h.OnSelect();
            await Step(2);
            var ax = Axes(g, hand);
            var inHand = WorldVerts(g).Select(v => hand.InverseTransformPoint(v)).Where(v => v.x > handMin.x && v.x < handMax.x && v.y > handMin.y && v.y < handMax.y && v.z > handMin.z && v.z < handMax.z).ToList();
            if (inHand.Count > 0)
            {
                Vector3 hc = Vector3.zero; foreach (var v in inHand) hc += v; hc /= inHand.Count;
                var local = WorldVerts(g).Select(v => g.transform.InverseTransformPoint(v)).ToList();
                Vector3 lb = Pca(local, out var lmean);
                Vector3 handleLocal = g.transform.InverseTransformPoint(hand.TransformPoint(hc));
                if (Vector3.Dot(lmean - handleLocal, lb) < 0) lb = -lb;
                Vector3 lu = Vector3.ProjectOnPlane(lmean - handleLocal, lb).normalized;
                Quaternion inHandRot = Quaternion.Inverse(hand.rotation) * g.transform.rotation;
                Note($"{refName} model: barrel {V(lb)}, up {V(lu)}, handle {V(handleLocal)}; in the hand: barrel {V(inHandRot * lb)}, up {V(inHandRot * lu)}");
                if (refName == "ToolGun_P") { toolAim = inHandRot * Vector3.forward; toolTop = inHandRot * Vector3.left; toolHandle = hc; }
                Note($"{refName}: {inHand.Count} vertices inside the hand, centred {V(hc)}; its root sits at {V(hand.InverseTransformPoint(g.transform.position))} turned {V(( Quaternion.Inverse(hand.rotation) * g.transform.rotation).eulerAngles)}");
            }
            refs[refName] = ax;
            Note($"{refName}: barrel {V(ax.barrel)}, top {V(ax.top)}, middle {V(ax.mid)}, length {ax.length:F2} m, lossy scale {V(g.transform.lossyScale)}");
            await Film(refName, hand, Vector3.up, Vector3.forward);
            h.OnDeselect(); Object.Destroy(g);
            await Step(1);
        }
        var tool = refs.TryGetValue("ToolGun_P", out var tg) ? tg : default;

        var guns = new (string prefab, Func<Transform, HLVRWeaponBase> make)[]
        {
            ("Pistol_P", h => Equip<Pistol>("Pistol_P", h)), ("SMG_P", h => Equip<SMG>("SMG_P", h)), ("AR2_P", h => Equip<AR2>("AR2_P", h)),
            ("Shotgun_P", h => Equip<Shotgun>("Shotgun_P", h)), ("Revolver_P", h => Equip<Revolver>("Revolver_P", h)),
            ("Crossbow_P", h => Equip<Crossbow>("Crossbow_P", h)), ("RocketLauncher_P", h => Equip<RocketLauncher>("RocketLauncher_P", h)),
            ("SniperRifle_P", h => Equip<SniperRifle>("SniperRifle_P", h)),
        };
        if (Environment.GetEnvironmentVariable("GPHYS_ONLY") == "sniper") guns = guns.Where(g => g.prefab == "SniperRifle_P").ToArray();
        foreach (var (prefab, make) in guns)
        {
            var w = make(hand);
            await Step(4);
            Vector3 aim = hand.InverseTransformDirection(w.AimForward).normalized;
            Vector3 top = hand.InverseTransformDirection(w.transform.up).normalized;
            var gripAt = FindDeep(w.transform, "grip");
            Vector3 grip = gripAt ? hand.InverseTransformPoint(gripAt.position) : Vector3.zero;
            var M = w.transform.localToWorldMatrix;
            Vector3 cx = M.GetColumn(0), cy = M.GetColumn(1), cz = M.GetColumn(2);
            float stretch = Mathf.Max(Mathf.Abs(cx.magnitude - 1), Mathf.Abs(cy.magnitude - 1), Mathf.Abs(cz.magnitude - 1));
            float shear = Mathf.Max(Mathf.Abs(Vector3.Dot(cx.normalized, cy.normalized)), Mathf.Abs(Vector3.Dot(cy.normalized, cz.normalized)), Mathf.Abs(Vector3.Dot(cx.normalized, cz.normalized)));
            Note($"{prefab}: aim {V(aim)} ({Vector3.Angle(aim, toolAim):F0} deg off the tool gun's), top {V(top)} ({Vector3.Angle(top, toolTop):F0} deg off), " +
                 $"grip {V(grip)} vs the tool gun's handle {V(toolHandle)} ({Vector3.Distance(grip, toolHandle) * 100f:F1} cm) and hand mesh middle {V(handMid)} ({Vector3.Distance(grip, handMid) * 100f:F1} cm), axis lengths {cx.magnitude:F3}/{cy.magnitude:F3}/{cz.magnitude:F3}, shear {shear:F3}");
            Expect(stretch < .01f && shear < .01f, $"{prefab} is not stretched or skewed by the hand's uneven scale");
            Expect(Vector3.Angle(aim, toolAim) < 5f && Vector3.Angle(top, toolTop) < 5f, $"{prefab} points and sits upright the way the tool gun does in the real hand");
            Expect(Vector3.Distance(grip, toolHandle) < .025f, $"{prefab} grip is where the tool gun's handle goes through the gorilla's palm");
            {
                Vector3 gf = w.AimForward.normalized, gu = Vector3.ProjectOnPlane(hand.TransformDirection(toolTop), gf).normalized, gr = Vector3.Cross(gu, gf);
                Vector3 o = gripAt ? gripAt.position : w.transform.position;
                string G(Vector3 p) { var d = p - o; return $"(f {Vector3.Dot(d, gf):F3}, u {Vector3.Dot(d, gu):F3}, r {Vector3.Dot(d, gr):F3})"; }
                var sb = new System.Text.StringBuilder($"{prefab} in gun frame from the grip (det {Vector3.Dot(Vector3.Cross(cx, cy), cz):F2}; meshes:" +
                    string.Join(",", w.GetComponentsInChildren<Renderer>(true).Select(r => $"{r.name} det {Vector3.Dot(Vector3.Cross(r.transform.right * r.transform.lossyScale.x, r.transform.up * r.transform.lossyScale.y), r.transform.forward * r.transform.lossyScale.z):F2}")) + "):");
                foreach (var n in new[] { "ValveBiped.Bip01_L_Hand", "ValveBiped.Bip01_L_Finger2", "ValveBiped.Bip01_L_Finger0", "ValveBiped.Bip01_L_Finger1", "ValveBiped.Bip01_R_Hand", "ValveBiped.Bip01_R_Finger2", "foregrip", "reloadpoint", "weapon_reloadpoint", "muzzle" })
                { var t = FindDeep(w.transform, n); if (t) sb.Append($" {n.Replace("ValveBiped.Bip01_", "")} {G(t.position)};"); }
                var vs = WorldVerts(w.gameObject).ToList();
                if (vs.Count > 0) sb.Append($" extents f {vs.Min(v => Vector3.Dot(v - o, gf)):F3}..{vs.Max(v => Vector3.Dot(v - o, gf)):F3} u {vs.Min(v => Vector3.Dot(v - o, gu)):F3}..{vs.Max(v => Vector3.Dot(v - o, gu)):F3} r {vs.Min(v => Vector3.Dot(v - o, gr)):F3}..{vs.Max(v => Vector3.Dot(v - o, gr)):F3}");
                Note(sb.ToString());
                var prof = new System.Text.StringBuilder($"{prefab} profile:");
                for (float f = -.15f; f <= .6f; f += .05f)
                {
                    var sl = vs.Where(v => Mathf.Abs(Vector3.Dot(v - o, gf) - f) < .025f).ToList();
                    if (sl.Count == 0) continue;
                    prof.Append($" [{f:F2}: u {sl.Min(v => Vector3.Dot(v - o, gu)):F2}..{sl.Max(v => Vector3.Dot(v - o, gu)):F2} r {sl.Min(v => Vector3.Dot(v - o, gr)):F2}..{sl.Max(v => Vector3.Dot(v - o, gr)):F2}]");
                }
                Note(prof.ToString());
            }
            await Step(6);
            {
                var gunVerts = WorldVerts(w.gameObject);
                string Tip(string bone) { var t = FindDeep(handBone, bone); if (!t) return bone + " missing"; return $"{bone} {gunVerts.Min(v => Vector3.Distance(v, t.position)) * 100f:F1} cm"; }
                Note($"{prefab} gun hand curled: {Tip("thumb.02.R")}, {Tip("f_index.03.R")}, {Tip("f_middle.03.R")}, {Tip("f_middle.02.R")} from the gun");
            }
            await Film(prefab, hand, toolAim, toolTop);
            if (handL) await LeftHandScenes(prefab, w, hand, handL.parent, toolAim, toolTop);
            Unequip(w);
            await Step(1);
        }
        Object.Destroy(rig);
        await Step(1);
    }

    static async Awaitable LeftHandScenes(string prefab, HLVRWeaponBase w, Transform gunHand, Transform handL, Vector3 aimLocal, Vector3 topLocal)
    {
        var root = handL.root;
        Transform fore = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "forearm.L" && t.parent && t.parent.name == "upper_arm.L");
        Transform upper = fore ? fore.parent : null;
        { var chain = new List<string>(); for (var t = handL; t; t = t.parent) chain.Add(t.name); var rc = new List<string>(); for (var t = gunHand; t; t = t.parent) rc.Add(t.name); Note($"  left chain {string.Join("<", chain)}; right chain {string.Join("<", rc)}"); }
        var keep = new[] { upper, fore, handL }.Where(t => t).Select(t => (t, t.localPosition, t.localRotation)).ToArray();
        int InFist()
        {
            var gunVerts = WorldVerts(w.gameObject);
            Vector3 c = handL.TransformPoint(GorillaHand.GripCentre(true)), axis = handL.forward;
            return gunVerts.Count(v => { var d = v - c; float a = Vector3.Dot(d, axis); return Mathf.Abs(a) < .04f && (d - axis * a).magnitude < .035f; });
        }

        {
            string type = w.GetType().Name;
            Transform gripT = HLVRWeaponBase.FindPart(w.transform, "grip");
            Vector3 g0 = gripT.position, f0 = w.AimForward, u0 = w.AimUp, rest0 = w.RestCentre(new HandRest(GripStyle.Under, "foregrip", Vector3.zero, default), 1f);
            float size = gunHand.parent ? gunHand.parent.lossyScale.y : 1f;
            var untuned = HLVRWeaponBase.Tuning[type];
            var tuned = w.DefaultTuning;
            tuned.gunMove = new Vector3(2f, 1f, -1f);
            tuned.gunTurn = new Vector3(10f, 0f, 0f);
            tuned.support.offset += new Vector3(0f, -.02f, 0f);
            HLVRWeaponBase.Tuning[type] = tuned;
            HLVRWeaponBase.ReseatAll();
            Vector3 r0 = Vector3.Cross(u0, f0);
            Vector3 moved = gripT.position - g0, want = (f0 * .02f + u0 * .01f - r0 * .01f) * size;
            float pitch = Vector3.SignedAngle(f0, w.AimForward, r0);
            Vector3 supportMoved = w.SupportHandPose(true, 1f).position;
            HLVRWeaponBase.Tuning[type] = untuned;
            Vector3 supportBack = w.SupportHandPose(true, 1f).position;
            HLVRWeaponBase.ReseatAll();
            Note($"{prefab} hold tuner: grip moved {V(moved * 100f)} cm (wanted {V(want * 100f)}), pitched {pitch:F1} deg, rest moved {(supportMoved - supportBack).magnitude * 100f:F1} cm; untuned grip back {Vector3.Distance(gripT.position, g0) * 100f:F2} cm");
            Expect((moved - want).magnitude < .002f && Mathf.Abs(pitch + 10f) < .5f, $"{prefab} hold tuner moves and pitches the gun about its grip");
            Expect(Vector3.Distance(gripT.position, g0) < .001f && Vector3.Angle(w.AimForward, f0) < .1f, $"{prefab} hold tuner puts the gun back when cleared");
        }

        var rest = w.SupportHandPose(true, 1f);
        PlaceHand(upper, fore, handL, rest);
        HandPoser.Request(true, w.SupportCurl);
        await Step(6);
        HandPoser.Request(true, w.SupportCurl);
        int fist = InFist();
        float nearest = WorldVerts(w.gameObject).Min(v => Vector3.Distance(v, handL.TransformPoint(GorillaHand.GripCentre(true))));
        Note($"{prefab} support hand at rest: {fist} gun vertices inside the fist, nearest {nearest * 100f:F1} cm from its middle");
        Expect(nearest < .045f, $"{prefab} support hand closes on the gun at its rest point");
        await FilmHeld(prefab + " support hand", gunHand, aimLocal, topLocal, () => { PlaceHand(upper, fore, handL, w.SupportHandPose(true, 1f)); HandPoser.Request(true, w.SupportCurl); });

        if (w.HasRack && !w.RackIsForegrip)
        {
            w.OnRackGrabbed();
            w.DriveRack(0f);
            await Step(2);
            Vector3 at0 = w.RackHandPose(true, 1f).position;
            w.DriveRack(.7f);
            await Step(2);
            Vector3 at1 = w.RackHandPose(true, 1f).position;
            float rode = Vector3.Dot(at1 - at0, -w.AimForward.normalized);
            Note($"{prefab} rack hand rode {rode * 100f:F1} cm back for 70% of {w.RackTravelWorld * 100f:F1} cm travel; off the bore line {Vector3.ProjectOnPlane(at1 - at0, w.AimForward).magnitude * 100f:F2} cm");
            Expect(Mathf.Abs(rode - .7f * w.RackTravelWorld) < .004f && Vector3.ProjectOnPlane(at1 - at0, w.AimForward).magnitude < .003f, $"{prefab} hand on the rack only moves back and forth with it");
            PlaceHand(upper, fore, handL, w.RackHandPose(true, 1f));
            HandPoser.Request(true, w.RackCurl);
            await Step(4);
            HandPoser.Request(true, w.RackCurl);
            fist = InFist();
            Note($"{prefab} rack hand: {fist} gun vertices inside the fist");
            await FilmHeld(prefab + " racking", gunHand, aimLocal, topLocal, () => { PlaceHand(upper, fore, handL, w.RackHandPose(true, 1f)); HandPoser.Request(true, w.RackCurl); });
            w.OnRackLetGo();
            await Step(2);
        }

        var item = w.TakeFromPocket();
        if (item)
        {
            item.Hold(handL, w.ItemInHand(true, 1f));
            PlaceHand(upper, fore, handL, w.InsertHandPose(true, 1f));
            HandPoser.Request(true, w.InsertCurl);
            await Step(3);
            var seat = w.SeatPose;
            float off = Vector3.Distance(item.transform.position, seat.position), turn = Quaternion.Angle(item.transform.rotation, seat.rotation);
            var ih = w.ItemInHand(true, 1f);
            Note($"  debug: item parent {(item.transform.parent ? item.transform.parent.name : "none")} local {V(item.transform.localPosition)} want {V(ih.position)}; hand at {V(handL.position)} want {V(w.InsertHandPose(true, 1f).position)}; seat {V(seat.position)} item {V(item.transform.position)}");
            Note($"{prefab} ammo in the hand at the seated pose: {off * 100f:F2} cm, {turn:F1} deg from the seat");
            Expect(off < .005f && turn < 2f, $"{prefab} ammo held in the drawn hand lands on the seat when the hand is pulled in");
            await FilmHeld(prefab + " loading", gunHand, aimLocal, topLocal, () => { PlaceHand(upper, fore, handL, w.InsertHandPose(true, 1f)); HandPoser.Request(true, w.InsertCurl); });
            item.Drop(Vector3.zero, Vector3.zero);
            Object.Destroy(item.gameObject);
        }
        foreach (var (t, p, r) in keep) { t.localPosition = p; t.localRotation = r; }
        await Step(2);
    }

    static void PlaceHand(Transform upper, Transform fore, Transform hand, Pose pose)
    {
        if (upper && fore)
        {
            Vector3 s = upper.position;
            Transform wrist = fore.childCount > 0 ? fore.GetChild(0) : null;
            float a = Vector3.Distance(upper.position, fore.position), b = wrist ? Vector3.Distance(fore.position, wrist.position) : a;
            Vector3 to = pose.position - s;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 1e-3f, a + b - 1e-3f);
            Vector3 dir = to.normalized;
            float along = (a * a - b * b + d * d) / (2f * d), h = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            Vector3 pole = Vector3.ProjectOnPlane(Vector3.down, dir).normalized;
            Vector3 elbow = s + dir * along + pole * h;
            upper.rotation = Quaternion.FromToRotation(fore.position - s, elbow - s) * upper.rotation;
            if (wrist) fore.rotation = Quaternion.FromToRotation(wrist.position - fore.position, pose.position - fore.position) * fore.rotation;
        }
        hand.SetPositionAndRotation(pose.position, pose.rotation);
    }

    static async Awaitable FilmHeld(string what, Transform hand, Vector3 barrelLocal, Vector3 topLocal, Action pose)
    {
        holdEach = pose;
        await Film(what, hand, barrelLocal, topLocal);
        holdEach = null;
    }
    static Action holdEach;

    static async Awaitable Film(string what, Transform hand, Vector3 barrelLocal, Vector3 topLocal)
    {
        look = null;
        Vector3 b = hand.TransformDirection(barrelLocal).normalized, t = Vector3.ProjectOnPlane(hand.TransformDirection(topLocal), b).normalized;
        if (t == Vector3.zero) t = Vector3.up;
        Vector3 side = Vector3.Cross(t, b).normalized, at = hand.position + b * .12f;
        label = what + " in the gorilla hand (side)";
        camera.transform.SetPositionAndRotation(at - side * .7f + t * .05f, Quaternion.LookRotation(side, t));
        await Step(15);
        label = what + " in the gorilla hand (top)";
        camera.transform.SetPositionAndRotation(at + t * .7f, Quaternion.LookRotation(-t, b));
        await Step(15);
        label = what + " in the gorilla hand (behind)";
        camera.transform.SetPositionAndRotation(hand.position - b * .45f + t * .12f - side * .12f, Quaternion.LookRotation(b * .45f - t * .12f + side * .12f, t));
        await Step(15);
    }

    static async Awaitable HoldScene()
    {
        label = "hold vs tool gun";
        Note("---- hold pose");
        camera.transform.position = RightRest + new Vector3(.75f, .15f, .25f);
        look = rightHand;
        camera.transform.LookAt(rightHand);

        var toolAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "ToolGun_P.prefab");
        var tool = Object.Instantiate(toolAsset);
        var th = tool.AddComponent<GPhysHoldable>();
        th.Setup(new[] { new GPhysHoldable.HoldPoint { point = FindDeep(tool.transform, "HoldPoint") } }, rightHand);
        th.OnSelect();
        await Seconds(.5f);
        var toolBounds = RendererBounds(tool);
        Vector3 toolCenter = rightHand.InverseTransformPoint(toolBounds.center);
        Note($"tool gun: bounds size {toolBounds.size:F2}, centre in hand {toolCenter:F3}");
        await Seconds(1f);
        th.OnDeselect();

        var expected = new Dictionary<string, (Type type, float min, float max)>
        {
            ["Pistol_P"] = (typeof(Pistol), .18f, .32f),
            ["SMG_P"] = (typeof(SMG), .35f, .75f),
            ["AR2_P"] = (typeof(AR2), .65f, 1.1f),
            ["Shotgun_P"] = (typeof(Shotgun), .8f, 1.25f),
            ["Revolver_P"] = (typeof(Revolver), .25f, .45f),
            ["Crossbow_P"] = (typeof(Crossbow), .7f, 1.3f),
            ["RocketLauncher_P"] = (typeof(RocketLauncher), .9f, 1.5f),
        };
        foreach (var kv in expected)
        {
            label = "hold " + kv.Key;
            var w = (HLVRWeaponBase)typeof(HLVRWeaponsLiveFixture).GetMethod(nameof(Equip), BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(kv.Value.type).Invoke(null, new object[] { kv.Key , null });
            await Seconds(.1f);
            var b = RendererBounds(w.gameObject);
            float length = Vector3.Dot(b.size, new Vector3(Mathf.Abs(w.AimForward.x), Mathf.Abs(w.AimForward.y), Mathf.Abs(w.AimForward.z)));
            float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
            Vector3 aimInHand = rightHand.InverseTransformDirection(w.AimForward);
            Vector3 muzzle = w.shootPoint.position;
            Note($"{kv.Key}: longest {longest:F2} m, along barrel {length:F2} m, aim in hand {aimInHand:F2}, muzzle {(muzzle - rightHand.position).magnitude:F2} m from hand, " +
                 $"centre in hand {rightHand.InverseTransformPoint(b.center):F3}, scale {w.transform.lossyScale.x:F2}");
            Expect(longest >= kv.Value.min && longest <= kv.Value.max, $"{kv.Key} is real size ({longest:F2} m, expected {kv.Value.min}-{kv.Value.max})");
            Expect(aimInHand.y > .97f, $"{kv.Key} barrel points along the hand like the tool gun");
            float front = Enumerable.Range(0, 8).Select(i => new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i < 4 ? b.min.z : b.max.z))
                .Max(v => Vector3.Dot(v - rightHand.position, w.AimForward));
            var hp = FindDeep(w.transform, "HoldPoint"); var mz = FindDeep(w.transform, "muzzle");
            Note($"{kv.Key} model space: grip {(hp ? w.transform.InverseTransformPoint(hp.position) : Vector3.zero):F3} muzzle {(mz ? w.transform.InverseTransformPoint(mz.position) : Vector3.zero):F3} " +
                 $"bounds min {w.transform.InverseTransformPoint(b.min):F2} max {w.transform.InverseTransformPoint(b.max):F2} " +
                 string.Join(" ", w.GetComponentsInChildren<Renderer>().Take(4).Select(r => r.name + (r is SkinnedMeshRenderer sm && sm.rootBone ? "<" + sm.rootBone.name : ""))));
            Note($"{kv.Key}: reaches {front:F2} m in front of the hand; muzzle {Vector3.Dot(muzzle - rightHand.position, w.AimForward):F2} m");
            var gripAt = FindDeep(w.transform, "grip");
            if (gripAt) Note($"{kv.Key}: grip attachment {(rightHand.InverseTransformPoint(gripAt.position)):F3} in the hand (palm is (0.04, 0.085, 0.05))");
            if (gripAt) Expect(Vector3.Distance(rightHand.InverseTransformPoint(gripAt.position), new Vector3(.04f, .085f, .05f)) < .015f, $"{kv.Key} grip sits in the palm");
            Expect(front > .1f && Vector3.Dot(muzzle - rightHand.position, w.AimForward) > -.05f, $"{kv.Key} points out in front of the hand");
            await Seconds(.8f);
            Unequip(w);
            await Step(1);
        }
    }

    static async Awaitable RevolverScene()
    {
        Note("---- revolver");
        RestPose();
        HLVRWeaponBase.VrOverride = true;
        var rev = Equip<Revolver>("Revolver_P");
        camera.transform.position = new Vector3(.9f, 1.55f, .75f);
        look = rightHand;
        await Seconds(.3f);
        {
            var sk = rev.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Bullets");
            if (sk)
            {
                var m = new Mesh(); sk.BakeMesh(m, true);
                var vs = m.vertices.Select(v => Quaternion.Inverse(rev.transform.rotation) * (sk.transform.rotation * v + sk.transform.position - rev.transform.position)).ToArray();
                var tr = m.triangles; var root = Enumerable.Range(0, vs.Length).ToArray();
                var weld = new Dictionary<Vector3Int, int>();
                for (int v = 0; v < vs.Length; v++) { var k = Vector3Int.RoundToInt(vs[v] * 2000f); if (!weld.TryGetValue(k, out int f)) weld[k] = f = v; root[v] = f; }
                int F(int v) { while (root[v] != v) v = root[v] = root[root[v]]; return v; }
                for (int t = 0; t < tr.Length; t += 3) { int a = F(tr[t]); root[F(tr[t + 1])] = a; root[F(tr[t + 2])] = a; }
                var groups = Enumerable.Range(0, vs.Length).Where(v => tr.Contains(v)).GroupBy(F).ToList();
                Note($"revolver Bullets mesh: {m.vertexCount} vertices, {groups.Count} pieces, submeshes {sk.sharedMesh.subMeshCount}, readable {sk.sharedMesh.isReadable}, bones {string.Join(",", sk.bones.Select(b => b ? b.name : "-"))}");
                foreach (var g in groups) { var b = new Bounds(vs[g.First()], Vector3.zero); foreach (var v in g) b.Encapsulate(vs[v]); Note($"  piece {g.Count()}v centre {V(b.center)} size {V(b.size)}"); }
                for (int i = 1; i <= 6; i++) { var bb = FindDeep(rev.transform, $"v_357.bullet00{i}"); if (bb) Note($"  bone {i} at {V(Quaternion.Inverse(rev.transform.rotation) * (bb.position - rev.transform.position))}"); }
            }
        }
        int Live() { int n = 0; foreach (var c in Field<Array>(rev, "chambers", typeof(Revolver))) if (c.ToString() == "Live") n++; return n; }
        bool Open() => Field<bool>(rev, "open", typeof(Revolver));
        Vector3 side = Vector3.Cross(rev.AimUp, rev.AimForward).normalized;
        float cylinderSide = Vector3.Dot(rev.SocketPosition - rev.transform.position, side) >= 0f ? 1f : -1f;
        Note($"revolver cylinder swings out to the {(cylinderSide > 0 ? "right" : "left")}");

        label = "revolver fire";
        int shots0 = ShootLibrary.Shots.Count;
        await Trigger();
        await Seconds(.6f);
        await Trigger();
        Expect(ShootLibrary.Shots.Count == shots0 + 2 && Live() == 4, $"revolver fires two of six ({Live()} live left)");

        async Awaitable Roll(float degreesPerSecond, float seconds)
        {
            Vector3 axis = rev.AimForward.normalized;
            int frames = Mathf.CeilToInt(seconds * 30f);
            await Step(frames, () => rightHand.rotation = Quaternion.AngleAxis(-degreesPerSecond * cylinderSide * Time.deltaTime, axis) * rightHand.rotation);
        }
        label = "revolver slow roll";
        var start = rightHand.rotation;
        await Roll(90f, .4f);
        Expect(!Open(), "a slow roll of the wrist leaves the cylinder shut");
        rightHand.rotation = start;
        await Step(10);
        label = "revolver flick open";
        await Roll(900f, .08f);
        await Roll(-900f, .08f);
        await Step(3);
        Expect(Open(), "a flick toward the cylinder side swings it out");
        await Seconds(.4f);
        Expect(Open(), "and the flick's own swing back doesn't shut it again");

        label = "revolver tip up";
        int before = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Count(r => r.name == "357_Round");
        Vector3 forwardNow = rev.AimForward.normalized;
        var tipUp = Quaternion.FromToRotation(forwardNow, (Vector3.up + forwardNow * .2f).normalized) * rightHand.rotation;
        await Move(rightHand, rightHand.position + Vector3.up * .1f, .5f, tipUp);
        await Step(5);
        var rounds = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Where(r => r.name == "357_Round").ToList();
        Note($"revolver dumped: {rounds.Count - before} round objects, {Live()} live left; first round mesh {(rounds.Count > 0 ? rounds[0].GetComponent<MeshFilter>().sharedMesh.vertexCount : 0)} vertices, size {(rounds.Count > 0 ? rounds[0].GetComponent<MeshFilter>().sharedMesh.bounds.size : Vector3.zero):F3}");
        Expect(rounds.Count - before == 6 && Live() == 0, "tipping the muzzle up drops all six rounds out of the cylinder");
        var sizes = rounds.Select(r => r.GetComponent<MeshFilter>().sharedMesh).Select(m => $"{m.vertexCount}v {m.bounds.size.magnitude * 100f:F1}cm").ToList();
        Note("revolver round meshes: " + string.Join(", ", sizes));
        Expect(rounds.All(r => r.GetComponent<MeshFilter>().sharedMesh.bounds.size.magnitude > .02f), "each dropped round is a whole cartridge");
        await Step(2);
        Note("revolver bullet bone scales after dumping: " + string.Join(", ", Enumerable.Range(1, 6).Select(i => FindDeep(rev.transform, $"v_357.bullet00{i}")).Select(b => b ? $"{b.localScale.x:F2}" : "-")) +
             $"; Bullets renderer {rev.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Bullets")?.enabled}; holdable mine {rev.GetComponent<GPhysHoldable>()?.isMine}");
        {
            var body = rev.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Body");
            if (body && body.sharedMesh.isReadable)
            {
                var counts = new Dictionary<string, int>();
                foreach (var bw in body.sharedMesh.boneWeights) { var n = body.bones[bw.boneIndex0] ? body.bones[bw.boneIndex0].name : "-"; counts[n] = counts.TryGetValue(n, out var c) ? c + 1 : 1; }
                Note("revolver Body vertices by main bone: " + string.Join(", ", counts.Where(kv => !kv.Key.StartsWith("ValveBiped")).OrderByDescending(kv => kv.Value).Select(kv => kv.Key + " " + kv.Value)));
                Note("revolver all bones: " + string.Join(", ", rev.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("v_357")).Select(t => $"{t.name}({t.localScale.x:F1})")));
            }
        }
        float y0 = rounds.Count > 0 ? rounds.Average(r => r.position.y) : 0f;
        label = "revolver rounds fall";
        camera.transform.position = rightHand.position + new Vector3(.45f, 0f, .35f);
        look = rightHand;
        await Seconds(.8f);
        float y1 = rounds.Count > 0 ? rounds.Where(r => r).Average(r => r.position.y) : 0f;
        Note($"revolver rounds fell {(y0 - y1) * 100f:F0} cm in .8 s");
        Expect(rounds.Count > 0 && y0 - y1 > .3f && rounds.All(r => !r.isKinematic && r.useGravity), "the dumped rounds fall with real physics");

        label = "revolver speedloader";
        await Move(rightHand, new Vector3(.35f, 1.3f, .35f), .4f, start);
        look = leftHand;
        Vector3 shoulder = head.position + new Vector3(-.22f, .02f, -.12f);
        await Move(leftHand, shoulder, .5f);
        input.leftGrab = true;
        await Step(2);
        var loader = HLVRHands.HeldItem;
        Expect(loader && loader.kind == HLVRAmmoKind.Magnum, "grip over the shoulder pulls a speedloader");
        if (loader)
        {
            Vector3 handToItem = loader.transform.position - leftHand.position;
            await Move(leftHand, rev.SocketPosition - handToItem, .5f);
            await Step(3);
        }
        Note($"revolver after loading: {Live()} live");
        Expect(Live() == 6, "the speedloader fills the cylinder");
        input.leftGrab = false;
        await Step(3);

        label = "revolver flick shut";
        look = rightHand;
        await Roll(-900f, .08f);
        await Roll(900f, .08f);
        await Step(3);
        Expect(!Open(), "a flick the other way snaps the cylinder shut");
        shots0 = ShootLibrary.Shots.Count;
        await Seconds(.4f);
        await Trigger();
        Expect(ShootLibrary.Shots.Count == shots0 + 1 && Live() == 5, "the reloaded revolver fires");

        label = "revolver button";
        input.rightControllerSecondaryButton = true; await Step(2); input.rightControllerSecondaryButton = false; await Step(8);
        bool openedByButton = Open();
        input.rightControllerSecondaryButton = true; await Step(2); input.rightControllerSecondaryButton = false; await Step(8);
        Expect(openedByButton && !Open(), "B swings the cylinder out and shuts it again");
        Unequip(rev);
        HLVRWeaponBase.VrOverride = null;
        await Step(2);
    }

    static async Awaitable PistolScene()
    {
        Note("---- pistol");
        RestPose();
        var pistol = Equip<Pistol>("Pistol_P");
        camera.transform.position = new Vector3(.9f, 1.55f, .75f);
        look = rightHand;
        await Seconds(.3f);

        var mzl = FindDeep(pistol.transform, "muzzle"); var hpt = FindDeep(pistol.transform, "HoldPoint");
        Note($"pistol world: root X {pistol.transform.right:F2} Y {pistol.transform.up:F2} Z {pistol.transform.forward:F2}; aim {pistol.AimForward:F2}; hand {rightHand.position:F3}; " +
             $"grip {(hpt ? hpt.position : Vector3.zero):F3}; muzzle {(mzl ? mzl.position : Vector3.zero):F3}; shootPoint {pistol.shootPoint.position:F3} fwd {pistol.shootPoint.forward:F2} parent {pistol.shootPoint.parent?.name}; " +
             $"fitted {Field<bool>(pistol, "fitted", typeof(HLVRWeaponBase))} pending {Field<bool>(pistol, "fitPending", typeof(HLVRWeaponBase))} modelFromAim {Field<Quaternion>(pistol, "modelFromAim", typeof(HLVRWeaponBase)).eulerAngles:F0} local {pistol.transform.localRotation.eulerAngles:F0} hand {rightHand.rotation.eulerAngles:F0} parent {pistol.transform.parent?.name} holdable {pistol.GetComponent<GPhysHoldable>() != null}");
        label = "pistol fire";
        int shots0 = ShootLibrary.Shots.Count, fx0 = FxCount(); fxPeak = 0;
        await Trigger();
        Expect(ShootLibrary.Shots.Count == shots0 + 1, "pistol fires on the trigger");
        if (ShootLibrary.Shots.Count > shots0)
        {
            var s = ShootLibrary.Shots.Last();
            float dot = Vector3.Dot((s.to - s.from).normalized, pistol.AimForward);
            Note($"pistol shot to {s.to:F3}");
            Note($"pistol shot from {s.from:F3} (muzzle {pistol.shootPoint.position:F3}) direction·aim {dot:F3}");
            Expect(Vector3.Distance(s.from, pistol.shootPoint.position) < .02f && dot > .98f, "pistol shoots from the muzzle down the barrel");
        }
        Expect(fxPeak > fx0, $"pistol muzzle flash (up to {fxPeak} effects live)");

        label = "pistol mag release";
        int loaded = pistol.GetCurrentAmmo();
        input.rightControllerSecondaryButton = true;
        await Step(2);
        input.rightControllerSecondaryButton = false;
        await Seconds(.6f);
        Note($"rounds: {loaded} before release, {pistol.GetCurrentAmmo()} after");
        Expect(pistol.GetCurrentAmmo() == 1, "B drops the mag, keeping the chambered round");

        label = "pistol grab mag";
        look = leftHand;
        Vector3 shoulder = head.position + new Vector3(-.22f, .02f, -.12f);
        await Move(leftHand, shoulder, .5f);
        Expect(HLVRHands.InAmmoPocket(leftHand.position), "left hand over the shoulder is in the ammo pocket");
        input.leftGrab = true;
        await Step(2);
        var mag = HLVRHands.HeldItem;
        Expect(mag && mag.kind == HLVRAmmoKind.Pistol, "grip over the shoulder pulls a pistol mag");

        if (mag)
        {
            Vector3 offset0 = leftHand.InverseTransformPoint(mag.transform.position);
            float worst = 0f;
            var rb = mag.GetComponent<Rigidbody>();
            Vector3 socket = pistol.SocketPosition;
            await Move(leftHand, socket + Vector3.down * .2f + Vector3.left * .1f, .6f, null,
                () => { if (mag) worst = Mathf.Max(worst, (leftHand.InverseTransformPoint(mag.transform.position) - offset0).magnitude); });
            Note($"held mag: drifted {worst * 100f:F1} cm from the palm, kinematic {rb && rb.isKinematic}, gravity {rb && rb.useGravity}");
            Expect(worst < .01f && (!rb || !rb.useGravity), "held mag stays in the hand (no gravity, no lag)");

            label = "pistol insert mag";
            Vector3 handToMag = mag.transform.position - leftHand.position;
            await Move(leftHand, pistol.SocketPosition - handToMag, .5f);
            await Step(2);
        }
        Expect(!HLVRHands.HeldItem, "the mag goes in when brought to the magwell");
        Note($"rounds after insert: {pistol.GetCurrentAmmo()}");
        input.leftGrab = false;
        await Step(3);

        label = "pistol empty";
        for (int i = 0; i < 25 && pistol.GetCurrentAmmo() > 0; i++) await Trigger();
        Expect(pistol.GetCurrentAmmo() == 0, "pistol runs dry");
        int dryShots = ShootLibrary.Shots.Count;
        await Trigger();
        Expect(ShootLibrary.Shots.Count == dryShots, "a dry pistol clicks");

        input.rightControllerSecondaryButton = true; await Step(2); input.rightControllerSecondaryButton = false; await Step(4);
        await Move(leftHand, shoulder, .45f);
        input.leftGrab = true; await Step(2);
        mag = HLVRHands.HeldItem;
        if (mag) { var off = mag.transform.position - leftHand.position; await Move(leftHand, pistol.SocketPosition - off, .45f); await Step(2); }
        input.leftGrab = false; await Step(3);
        Expect(pistol.GetCurrentAmmo() == 0 || pistol.GetCurrentAmmo() == 18, "fresh mag, nothing chambered yet");

        label = "pistol rack";
        await RackTest(pistol, "pistol");
        Note($"rounds after rack: {pistol.GetCurrentAmmo()}");
        Expect(pistol.GetCurrentAmmo() == 19 || pistol.GetCurrentAmmo() == 18, "racking chambers a round");
        int before = ShootLibrary.Shots.Count;
        await Trigger();
        Expect(ShootLibrary.Shots.Count == before + 1, "pistol fires after the rack");
        Unequip(pistol);
        await Step(3);
    }

    static async Awaitable RackTest(HLVRWeaponBase w, string name, bool pushBack = false)
    {
        Transform grab = Field<Transform>(w, "rackGrab", typeof(HLVRWeaponBase));
        Expect(grab, name + " has a rack part");
        if (!grab) return;
        look = grab;
        Vector3 approach = grab.position - w.AimForward * .02f + rightHand.TransformDirection(Vector3.forward) * .03f;
        Expect(w.NearRack(approach), $"{name}: hand on the rack part is close enough to take it");
        await Move(leftHand, approach, .5f);
        input.leftGrab = true;
        await Step(2);
        Expect(HLVRHands.HoldingRack, name + ": grip takes the rack");
        bool claimed = HLVRHands.ClaimsLeftGrab(leftHand.position);
        if (w.RackIsForegrip) Expect(!claimed && w.TryGetForegrip(leftHand.position, .12f, out _), name + ": the hand on it also counts as the two-handed support grip");
        else Expect(claimed, name + ": the hand on it is racking, not a support grip");
        Vector3 offset0 = w.RackOffsetLocal;
        Vector3 back = w.RackPullDirection * (w.RackTravelWorld + .01f);
        float peak = 0f;
        await Move(leftHand, leftHand.position + back, .25f, null, () => peak = Mathf.Max(peak, w.RackValue));
        Note($"{name}: pulled {back.magnitude * 100f:F1} cm, rack travel {w.RackTravelWorld * 100f:F1} cm, rack value peaked {peak:F2}");
        Expect(peak > .95f, name + ": a pull the length of the travel racks it fully");
        float slid = w.transform.TransformVector(w.RackOffsetLocal - offset0).magnitude;
        Note($"{name}: support hand slide {slid * 100f:F1} cm");
        if (w.RackIsForegrip) Expect(Mathf.Abs(slid - w.RackTravelWorld * w.RackValue) < .005f, name + ": the slide the support hand rides matches the rack travel");
        if (pushBack) await Move(leftHand, leftHand.position - back, .25f);
        input.leftGrab = false;
        await Step(6);
        Expect(!HLVRHands.HoldingRack, name + ": letting go releases the rack");
        look = rightHand;
    }

    static async Awaitable ShotgunScene()
    {
        Note("---- shotgun");
        RestPose();
        var sg = Equip<Shotgun>("Shotgun_P");
        camera.transform.position = new Vector3(1.0f, 1.6f, .9f);
        look = rightHand;
        await Seconds(.3f);
        label = "shotgun fire";
        int s0 = ShootLibrary.Shots.Count;
        await Trigger();
        int pellets = ShootLibrary.Shots.Count - s0;
        Note($"shotgun: {pellets} pellets, rounds {sg.GetCurrentAmmo()}");
        Expect(pellets > 0, "shotgun fires");
        if (pellets > 0)
        {
            Vector3 mean = Vector3.zero;
            foreach (var s in ShootLibrary.Shots.Skip(s0)) mean += (s.to - s.from).normalized;
            Expect(Vector3.Dot(mean.normalized, sg.AimForward) > .97f, "shotgun pellets go down the barrel");
        }
        int s1 = ShootLibrary.Shots.Count;
        await Trigger();
        Expect(ShootLibrary.Shots.Count == s1, "shotgun needs a pump before the next shot");

        label = "shotgun pump";
        await RackTest(sg, "shotgun pump", pushBack: true);
        await Seconds(.2f);
        int s2 = ShootLibrary.Shots.Count;
        await Trigger();
        Expect(ShootLibrary.Shots.Count > s2, "shotgun fires after pumping");

        label = "shotgun shell from hip";
        int r0 = sg.GetCurrentAmmo();
        look = leftHand;
        Vector3 hip = head.position + new Vector3(-.25f, -.8f, .05f);
        await Move(leftHand, hip, .5f);
        Expect(HLVRHands.InAmmoPocket(leftHand.position), "left hand at the hip is in the ammo pocket");
        input.leftGrab = true;
        await Step(2);
        var shell = HLVRHands.HeldItem;
        Expect(shell && shell.kind == HLVRAmmoKind.Buckshot, "grip at the hip pulls a shell");
        if (shell)
        {
            var off = shell.transform.position - leftHand.position;
            await Move(leftHand, sg.SocketPosition - off, .55f);
            await Step(2);
        }
        input.leftGrab = false;
        await Step(3);
        Note($"shotgun rounds {r0} -> {sg.GetCurrentAmmo()}");
        Expect(sg.GetCurrentAmmo() == r0 + 1, "shell loads into the shotgun");
        Unequip(sg);
        await Step(3);
    }

    static async Awaitable CrossbowScene()
    {
        Note("---- crossbow");
        RestPose();
        var xb = Equip<Crossbow>("Crossbow_P");
        camera.transform.position = new Vector3(1.4f, 1.7f, 1.2f);
        look = rightHand;
        await Seconds(.4f);
        label = "crossbow fire";
        Vector3 firedFrom = xb.shootPoint.position;
        await Trigger();
        var bolt = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).FirstOrDefault(m => m.GetType().Name == "CrossbowBolt");
        Expect(bolt, "crossbow launches a bolt");
        if (bolt)
        {
            Vector3 start = firedFrom;
            look = bolt.transform;
            Vector3 last = start;
            float moved = 0f;
            await Seconds(1.2f, () => { if (bolt) { moved += (bolt.transform.position - last).magnitude; last = bolt.transform.position; } });
            Vector3 travel = last - start;
            Note($"bolt: from {start:F2} to {last:F2}, direction·aim {Vector3.Dot(travel.normalized, xb.AimForward):F3}");
            Expect(Vector3.Dot(travel.normalized, xb.AimForward) > .97f, "bolt flies where the crossbow points");
            Expect(Mathf.Abs(last.z - (9f - .15f)) < .5f, "bolt sticks in the wall");
            await Seconds(.5f);
            Expect(bolt && (bolt.transform.position - last).magnitude < .01f, "bolt stays stuck");
        }
        look = rightHand;
        label = "crossbow reload";
        Vector3 shoulder = head.position + new Vector3(-.22f, .02f, -.12f);
        await Move(leftHand, shoulder, .45f);
        input.leftGrab = true;
        await Step(2);
        var rebar = HLVRHands.HeldItem;
        Expect(rebar && rebar.kind == HLVRAmmoKind.Bolt, "grip over the shoulder pulls a bolt");
        if (rebar)
        {
            var off = rebar.transform.position - leftHand.position;
            await Move(leftHand, xb.SocketPosition - off, .55f);
            await Step(2);
        }
        input.leftGrab = false;
        await Step(3);
        Expect(xb.GetCurrentAmmo() == 1, "bolt loads into the crossbow");
        Unequip(xb);
        await Step(3);
    }

    static async Awaitable RocketScene()
    {
        Note("---- rpg");
        RestPose();
        var rpg = Equip<RocketLauncher>("RocketLauncher_P");
        camera.transform.position = new Vector3(1.2f, 1.8f, -.6f);
        look = rightHand;
        await Seconds(.5f);
        label = "rpg laser";
        var laser = rpg.laser;
        Expect(laser && laser.Lit, "rpg laser is on while held");
        if (laser)
        {
            var beam = laser.BeamLine;
            var dot = beam ? beam.transform.Find("RpgLaserDot") : null;
            Expect(beam && beam.enabled && beam.sharedMaterial && beam.sharedMaterial.GetTexture("_MainTex").name == "rocketlaser", "rpg beam uses the bundle's rocket laser");
            Expect(dot && dot.GetComponent<Renderer>().enabled, "rpg dot is drawn");
            Vector3 a = beam.GetPosition(0), b = beam.GetPosition(1);
            var bounds = RendererBounds(rpg.transform.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault()?.gameObject ?? rpg.gameObject);
            Note($"laser from {a:F3} to {b:F3}; hand {rightHand.position:F3}; launcher bounds {bounds.center:F2} ± {bounds.extents:F2}");
            Expect(bounds.Contains(a) && (a - rightHand.position).magnitude > .1f, "laser starts on the launcher, not at the hand");
            Expect(Physics.Raycast(a, rpg.AimForward, out var wall) && (wall.point - b).magnitude < .05f, "rpg dot is on whatever it points at");
            Expect(dot && (dot.position - b).magnitude < .03f, "rpg dot sits at the end of the beam");
            var (campos, camrot) = (camera.transform.position, camera.transform.rotation);
            look = null;
            // the dot faces the main camera. only for the pictures, without a headset the rocket would follow it too.
            camera.tag = "MainCamera";
            camera.transform.position = a - rpg.AimForward * .9f + Vector3.up * .35f + Vector3.right * .3f;
            camera.transform.LookAt(b);
            await Step(3);
            File.WriteAllBytes("rpg-laser.png", pixels.EncodeToPNG());
            camera.transform.position = b - rpg.AimForward * 1.2f + Vector3.right * .5f;
            camera.transform.LookAt(b);
            await Step(3);
            File.WriteAllBytes("rpg-dot.png", pixels.EncodeToPNG());
            // same laser, npc style: thinks at 10hz and stops on its own once nobody aims it.
            var npc = RpgLaser.Create(new GameObject("NpcMuzzle").transform);
            npc.transform.parent.position = new Vector3(-2f, 1.4f, 2f);
            npc.Aim(new Vector3(-2f, 1f, 8.8f), Vector3.back, .3f, .06f);
            await Step(2);
            npc.Aim(new Vector3(-1f, 1f, 8.8f), Vector3.back, .3f, .06f);
            await Step(1);
            Expect(npc.Lit && npc.Point.x > -2f && npc.Point.x < -1f, "npc dot slides instead of jumping");
            await Seconds(.6f);
            Expect(!npc.Lit && !npc.BeamLine.enabled, "npc laser goes out when it stops guiding");
            var leftovers = npc.BeamLine.gameObject;
            Object.Destroy(npc.transform.parent.gameObject);
            await Step(2);
            Expect(!leftovers, "npc laser leaves with whoever had it");
            rpg.rocketType = RocketType.Mortar;
            await Step(2);
            Expect(!laser.Lit && !beam.enabled, "no laser on the other rocket types");
            rpg.rocketType = RocketType.Normal;
            camera.tag = "Untagged";
            camera.transform.SetPositionAndRotation(campos, camrot);
            look = rightHand;
            await Step(2);
        }
        label = "rpg fire";
        int before = Object.FindObjectsByType<Rocket>(FindObjectsSortMode.None).Length;
        await Trigger();
        var rocket = Object.FindObjectsByType<Rocket>(FindObjectsSortMode.None).FirstOrDefault();
        Expect(rocket, "rpg launches a rocket");
        if (rocket)
        {
            Vector3 p0 = rocket.transform.position;
            look = rocket.transform;
            await Seconds(.4f);
            Vector3 dir = (rocket.transform.position - p0).normalized;
            Note($"rocket direction·aim {Vector3.Dot(dir, rpg.AimForward):F3}, launched {(p0 - rpg.shootPoint.position).magnitude:F2} m from the muzzle");
            Expect(Vector3.Dot(dir, rpg.AimForward) > .97f, "rocket leaves down the tube");
            Object.Destroy(rocket.gameObject);
        }
        look = rightHand;
        Unequip(rpg);
        await Step(3);
    }

    static async Awaitable CrowbarScene()
    {
        Note("---- crowbar");
        RestPose();
        var cb = Equip<Crowbar>("Crowbar_P");
        camera.transform.position = new Vector3(.3f, 1.9f, 1.9f);
        look = rightHand;
        await Seconds(.5f);
        Expect(!cb.GetComponentInChildren<Collider>(true) && !cb.GetComponentInChildren<Rigidbody>(true), "a held crowbar has no colliders and no rigidbody");

        static void Clear()
        {
            GPhys.Types.DecalSystem.Marks.Clear();
            Usings.Rics.Clear();
            ShootLibrary.Damage.Clear();
            GPhys.Types.BloodSystem.Splashes = 0;
        }
        static string Hits() => string.Join(", ", GPhys.Types.DecalSystem.Marks.Select(m => $"{m.what} {m.at:F2}"));
        static int Count(string what) => GPhys.Types.DecalSystem.Marks.Count(m => m.what == what);

        Clear();
        label = "crowbar swing across body";
        for (int i = 0; i < 3; i++)
        {
            await Move(rightHand, new Vector3(-.3f, 1.3f, .25f), .12f, AimHand(new Vector3(-1, .3f, .4f)));
            await Move(rightHand, new Vector3(.35f, 1.55f, .2f), .12f, AimHand(new Vector3(1, .4f, .2f)));
        }
        Expect(Hits() == "", "crowbar never hits its own player " + Hits());

        // the top of the bar is over the fist, so a chop is the hand turning over.
        var up = AimHand(Vector3.forward);
        var down = Quaternion.AngleAxis(80f, Vector3.right) * up;
        Vector3 raised = new(.75f, 1.5f, .1f), chopped = new(.75f, 1.35f, .25f);
        async Awaitable Chop()
        {
            await Move(rightHand, raised, .3f, up);
            await Seconds(.2f);
            Clear();
            await Move(rightHand, chopped, .14f, down);
            await Seconds(.4f);
        }
        await Chop();
        Vector3 tip = cb.transform.TransformPoint(new Vector3(0f, .31f, .1f));
        Note($"chop ends with the tip at {tip:F2}");
        Expect(Hits() == "", "chopping at nothing hits nothing " + Hits());

        label = "crowbar chop wood";
        var crate = Box(tip - Vector3.up * .1f, new Vector3(.35f, .35f, .35f), new Color(.6f, .45f, .25f));
        crate.name = "Crate";
        await Chop();
        Expect(GPhys.Types.DecalSystem.Marks.Count == 1 && Count("Crate") == 1, "one chop is one hit " + Hits());
        Expect(Usings.Rics.Count == 0, "wood doesn't spark");

        label = "crowbar rests on crate";
        Clear();
        for (int i = 0; i < 30; i++)
        {
            rightHand.SetPositionAndRotation(chopped + UnityEngine.Random.insideUnitSphere * .006f, Quaternion.Euler(UnityEngine.Random.insideUnitSphere * 1.5f) * down);
            await Step();
        }
        Expect(Hits() == "", "shaking on something it's resting in stays quiet " + Hits());

        label = "crowbar chop metal";
        crate.name = "Metal";
        await Chop();
        Expect(Count("Metal") == 1 && Usings.Rics.Count == 1, $"metal ricochets once ({Usings.Rics.Count}) " + Hits());
        Expect(Usings.Rics.Count == 1 && (Usings.Rics[0].at - tip).magnitude < .35f && Vector3.Dot(Usings.Rics[0].normal, Vector3.down) < .5f, "sparks come off the metal, by the hook");
        Expect(FxCount() > 0 || fxPeak > 0, "the sparks get drawn");
        await Chop();
        Expect(Count("Metal") == 1, "the next chop hits again " + Hits());

        label = "crowbar handle only";
        Object.Destroy(crate);
        await Seconds(.1f);
        await Move(rightHand, chopped, .3f, down);
        // halfway up the shaft, under the part that counts.
        var post = Box(cb.transform.TransformPoint(new Vector3(0f, -.02f, 0f)) - Vector3.up * .05f, new Vector3(.3f, .1f, .08f), Color.gray);
        post.name = "Post";
        await Chop();
        Expect(Count("Post") == 0, "the shaft doesn't hit anything " + Hits());
        Object.Destroy(post);

        label = "crowbar npc";
        var npc = Box(tip - Vector3.up * .1f, new Vector3(.35f, .35f, .35f), new Color(.6f, .3f, .25f));
        npc.name = "Npc";
        npc.AddComponent<FixtureTarget>();
        await Chop();
        Expect(ShootLibrary.Damage.SequenceEqual(new[] { "Npc 10" }) && GPhys.Types.BloodSystem.Splashes == 1 && Usings.Rics.Count == 0, "an npc takes 10 and bleeds: " + string.Join(", ", ShootLibrary.Damage));
        npc.GetComponent<FixtureTarget>().Bleeds = false;
        await Chop();
        Expect(ShootLibrary.Damage.Count == 1 && GPhys.Types.BloodSystem.Splashes == 0 && Usings.Rics.Count == 1, "a machine takes it and sparks");
        Object.Destroy(npc);

        label = "crowbar run past";
        await Move(rightHand, raised, .3f, up);
        var runWall = Box(player.position + new Vector3(.75f, 1.5f, 1.2f), new Vector3(.6f, 1.2f, .1f), Color.gray);
        runWall.name = "RunWall";
        await Seconds(.2f);
        Clear();
        // the whole player goes, hands and all.
        for (int i = 0; i < 10; i++)
        {
            player.position += Vector3.forward * .2f;
            rightHand.position += Vector3.forward * .2f;
            await Step();
        }
        Expect(Hits() == "", "running into a wall isn't a swing " + Hits());
        Object.Destroy(runWall);
        player.position = Vector3.zero;
        RestPose();
        await Seconds(.3f);

        label = "crowbar desktop";
        HEVSuit.IsDesktop = true;
        var eye = new GameObject("Eye");
        eye.transform.position = new Vector3(3f, 1.6f, 0f);
        GorillaTagger.Instance.mainCamera = eye;
        const float hu = .019f;
        async Awaitable<float> Hold(float seconds)
        {
            await Seconds(.5f);
            Clear();
            GPhys.PhysNetwork.PhysNetworking.Actions.Clear();
            DesktopMouse.Attack = true;
            await Seconds(seconds);
            DesktopMouse.Attack = false;
            return GPhys.PhysNetwork.PhysNetworking.Actions.Count(a => a == "swing");
        }
        float swings = await Hold(2f);
        Expect(swings == 5, $"holding attack swings every .4s ({swings} in 2s)");
        Expect(Hits() == "", "and misses thin air " + Hits());
        var target = Box(eye.transform.position + new Vector3(0f, 0f, 74f * hu + .1f), new Vector3(.5f, .5f, .2f), Color.gray);
        target.name = "Metal74";
        await Hold(.1f);
        Expect(Count("Metal74") == 1 && Usings.Rics.Count == 1 && Vector3.Dot(Usings.Rics[0].normal, Vector3.back) > .9f, "reaches 74 units down the crosshair, ric faces out " + Hits());
        target.transform.position += Vector3.forward * (2f * hu);
        await Hold(.1f);
        Expect(Hits() == "", "and not 76 " + Hits());
        target.transform.position = eye.transform.position + new Vector3(10f * hu + .25f, 0f, 40f * hu + .1f);
        await Hold(.1f);
        Expect(Count("Metal74") == 1, "the hull catches what the ray just missed " + Hits());
        target.AddComponent<FixtureTarget>();
        target.transform.position = eye.transform.position + new Vector3(10f * hu + .25f, 0f, .15f);
        await Hold(.1f);
        Expect(ShootLibrary.Damage.Count == 0, "but not somebody off to the side");
        var prop = target.AddComponent<Rigidbody>();
        Object.Destroy(target.GetComponent<FixtureTarget>());
        prop.useGravity = false;
        prop.mass = 10f;
        prop.transform.position = eye.transform.position + new Vector3(0f, 0f, 40f * hu + .1f);
        await Hold(.1f);
        Note($"a 10kg prop leaves at {prop.linearVelocity.magnitude:F2} m/s, valve's is {300f * hu:F2}");
        Expect(Mathf.Abs(prop.linearVelocity.z - 300f * hu) < .4f, "props get valve's shove");
        Object.Destroy(target);

        ViewPunch.Add(2f, -2f);
        Vector2 turned = Vector2.zero;
        float peak = 0f;
        for (int i = 0; i < 180; i++) { turned += ViewPunch.Step(1f / 60f); peak = Mathf.Max(peak, turned.magnitude); }
        Note($"view punch peaks at {peak:F2} degrees");
        Expect(peak > 1f && peak < 5f && turned.magnitude < .05f, "the view gets kicked and comes back");

        HEVSuit.IsDesktop = false;
        GorillaTagger.Instance.mainCamera = null;
        Object.Destroy(eye);
        Unequip(cb);
        await Step(3);
    }
}
