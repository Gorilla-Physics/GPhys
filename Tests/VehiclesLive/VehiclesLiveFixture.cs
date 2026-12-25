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

// Drives the real Jalopy and ScoutCar controllers (GVehicle.cs, Jalopy.cs, ScoutCar.cs) on their real prefabs in play
// mode, through the same stick input a player uses, and records Videos/VehiclesLive.mp4 with a pass/fail report.
// Checks the things that were reported broken: the cars must sit on their wheels (not hover), drive the way the
// body faces, turn without rolling over, take a ramp, and seat the driver on the steering-wheel side facing forward.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.Objects.Vehicles;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VehiclesLiveFixture
{
    const string Key = "VehiclesLiveFixture.Run";
    const int W = 640, H = 400;
    static Camera camera;
    static Texture2D pixels;
    static int frames;
    static string error, label = "";
    static readonly StringBuilder report = new(), trace = new();
    static readonly List<string> failures = new();
    static ControllerInputPoller input;
    static GVehicle car;
    static Rigidbody body;
    static WheelCollider[] wheels;
    static bool chaseCam = true;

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
        Debug.Log("[vehicles live] " + line);
        if (!ok) failures.Add(what);
    }

    static void Note(string what) { report.AppendLine("     " + what); Debug.Log("[vehicles live] " + what); }

    static float Up => car ? Vector3.Dot(car.transform.up, Vector3.up) : 1f;
    static int Grounded => wheels.Count(w => w && w.isGrounded);
    static float ForwardSpeed => body ? Vector3.Dot(body.linearVelocity, car.transform.forward) : 0f;

    static float WheelGap()
    {
        float worst = 0f;
        foreach (var w in wheels)
        {
            if (!w) continue;
            w.GetWorldPose(out var p, out _);
            float gap = p.y - w.radius * w.transform.lossyScale.y - GroundY(p);
            worst = Mathf.Max(worst, gap);
        }
        return worst;
    }

    static (float gap, float offset)[] TyreFit()
    {
        var verts = new List<Vector3>(); var owner = new List<string>();
        foreach (var r in car.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            Mesh m = null; Matrix4x4 toWorld = r.transform.localToWorldMatrix;
            if (r is SkinnedMeshRenderer sk) { m = new Mesh(); sk.BakeMesh(m, true); }
            else if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh && mf.sharedMesh.isReadable) m = mf.sharedMesh;
            if (!m) continue;
            foreach (var v in m.vertices) { verts.Add(toWorld.MultiplyPoint3x4(v)); owner.Add(r.name); }
            if (r is SkinnedMeshRenderer) Object.Destroy(m);
        }
        var result = new (float, float)[wheels.Length];
        for (int i = 0; i < wheels.Length; i++)
        {
            var w = wheels[i];
            if (!w) continue;
            w.GetWorldPose(out var centre, out _);
            float r = w.radius * w.transform.lossyScale.y;
            Vector3 c = CarAxes(centre);
            float lo = float.MaxValue, hi = float.MinValue, loWorld = float.MaxValue; string loName = "";
            for (int k = 0; k < verts.Count; k++)
            {
                var v = verts[k];
                Vector3 l = CarAxes(v);
                if (Mathf.Abs(l.x - c.x) > .22f || Mathf.Abs(l.z - c.z) > r * 1.6f || l.y > c.y + r * 1.6f) continue;
                if (Mathf.Abs(l.z - c.z) > .6f * r) continue;
                if (l.y < lo) loName = owner[k];
                lo = Mathf.Min(lo, l.y); hi = Mathf.Max(hi, l.y); loWorld = Mathf.Min(loWorld, v.y);
            }
            if (lo == float.MaxValue) continue;
            var bone = FindDeep(car.transform, new[] { "Rig_Buggy.Wheel_FL_Rotate", "Rig_Buggy.Wheel_FR_Rotate", "Rig_Buggy.Wheel_RL", "Rig_Buggy.Wheel_RR" }[i]);
            if (DumpTyres && bone) Note($"  tyre {i}: bone {bone.name} centre {CarAxes(bone.position):F3}, drawn radius {CarAxes(bone.position).y - lo:F3}, collider centre {c:F3} radius {r:F3}, bone parent {bone.parent?.name}");
            if (DumpTyres) Note($"  tyre {i}: lowest vertex from {loName}, tyre span {lo:F2}..{hi:F2} local, wheel centre {c:F2} r {r:F2}, car scale {car.transform.lossyScale:F2}");
            result[i] = (loWorld - GroundY(centre), lo - (c.y - r));
        }
        return result;
    }

    static Vector3 CarAxes(Vector3 world) => Quaternion.Inverse(car.transform.rotation) * (world - car.transform.position);

    static bool DumpTyres;
    static string FitText((float gap, float offset)[] fit) =>
        string.Join(", ", fit.Select((f, i) => $"{new[] { "FL", "FR", "RL", "RR" }[i]} gap {f.gap * 100f:F1} cm, tyre bottom vs wheel {f.offset * 100f:F1} cm"));

    static Vector3 Centre(WheelCollider w) { w.GetWorldPose(out var p, out _); return p; }

    static float GroundY(Vector3 at) => Physics.Raycast(at + Vector3.up * 5f, Vector3.down, out var hit, 20f, 1 << 0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(car.transform) ? hit.point.y : 0f;

    static async Awaitable Step(int count = 1, Action each = null)
    {
        for (int i = 0; i < count; i++)
        {
            await Awaitable.NextFrameAsync();
            if (error != null) throw new Exception(error);
            each?.Invoke();
            if (car)
            {
                var p = car.transform.position;
                string w = string.Join(" ", wheels.Select(x => x ? $"{x.motorTorque:F0}/{x.brakeTorque:F0}/{x.rpm:F0}/{x.steerAngle:F0}" : "-"));
                trace.AppendLine($"{frames,5} {label,-22} pos {p.x,7:F2} {p.y,6:F2} {p.z,7:F2} fwd {ForwardSpeed,6:F2} up {Up,5:F2} grounded {Grounded} gap {WheelGap(),5:F2} stick {input.rightControllerPrimary2DAxis.x,4:F1},{input.rightControllerPrimary2DAxis.y,4:F1} wheels(m/b/rpm/steer) {w} {Fields()}");
                if (chaseCam)
                {
                    Vector3 at = car.transform.position + Vector3.up * .6f;
                    Vector3 back = Vector3.ProjectOnPlane(-car.transform.forward, Vector3.up).normalized;
                    if (back.sqrMagnitude < .1f) back = Vector3.back;
                    Vector3 side = Vector3.Cross(Vector3.up, back);
                    Vector3 want = at + back * 5.5f + side * 2.5f + Vector3.up * 2.2f;
                    camera.transform.position = Vector3.Lerp(camera.transform.position, want, .12f);
                    camera.transform.rotation = Quaternion.Slerp(camera.transform.rotation, Quaternion.LookRotation(at - camera.transform.position), .2f);
                }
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

    static async Awaitable Seconds(float s, Action each = null) => await Step(Mathf.RoundToInt(s * 30), each);

    static GameObject Box(Vector3 pos, Vector3 size, Color c, Quaternion? rot = null)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.SetPositionAndRotation(pos, rot ?? Quaternion.identity);
        g.transform.localScale = size;
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    static GVehicle Spawn(string prefab, Vector3 pos, float yaw)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/" + prefab + ".prefab");
        Expect(asset, prefab + " loads");
        var go = Object.Instantiate(asset, pos, Quaternion.Euler(0, yaw, 0));
        go.layer = 18;
        var all = go.GetComponentsInChildren<WheelCollider>(true);
        WheelCollider Find(params string[] names) => names.Select(n => all.FirstOrDefault(w => w.name == n)).FirstOrDefault(w => w);
        if (prefab == "Jalopy_P")
        {
            var j = go.AddComponent<Jalopy>();
            j.frontLeftWheel = Find("LColF"); j.frontRightWheel = Find("RColF"); j.rearLeftWheel = Find("LCol"); j.rearRightWheel = Find("RCol");
            j.frontLeftWheelTransform = j.findBone("Rig_Buggy.Wheel_FL_Rotate") ?? j.frontLeftWheel.transform;
            j.frontRightWheelTransform = j.findBone("Rig_Buggy.Wheel_FR_Rotate") ?? j.frontRightWheel.transform;
            j.rearLeftWheelTransform = j.findBone("Rig_Buggy.Wheel_RL") ?? j.rearLeftWheel.transform;
            j.rearRightWheelTransform = j.findBone("Rig_Buggy.Wheel_RR") ?? j.rearRightWheel.transform;
            j.engineAudio = go.GetComponent<AudioSource>();
            j.seatTransform = j.findBone("Seat");
            wheels = new[] { j.frontLeftWheel, j.frontRightWheel, j.rearLeftWheel, j.rearRightWheel };
            foreach (var w in wheels) j.SetupWheelCollider(w);
            car = j;
        }
        else
        {
            var s = go.AddComponent<ScoutCar>();
            s.frontLeftWheel = Find("WheelFL", "LColF"); s.frontRightWheel = Find("WheelFR", "RColF");
            s.rearLeftWheel = Find("WheelRL", "LCol"); s.rearRightWheel = Find("WheelRR", "RCol");
            s.frontLeftWheelTransform = s.frontLeftWheel.transform; s.frontRightWheelTransform = s.frontRightWheel.transform;
            s.rearLeftWheelTransform = s.rearLeftWheel.transform; s.rearRightWheelTransform = s.rearRightWheel.transform;
            s.engineAudio = go.GetComponent<AudioSource>();
            s.seatTransform = FindDeep(go.transform, "Seat");
            wheels = new[] { s.frontLeftWheel, s.frontRightWheel, s.rearLeftWheel, s.rearRightWheel };
            foreach (var w in wheels) s.SetupWheelCollider(w);
            car = s;
        }
        Expect(wheels.All(w => w), prefab + " has all four wheel colliders");
        body = go.GetComponent<Rigidbody>();
        return car;
    }

    static Transform FindDeep(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform c in t) { var f = FindDeep(c, n); if (f) return f; }
        return null;
    }

    static string Fields()
    {
        var sb = new StringBuilder();
        foreach (var n in new[] { "throttleInput", "m_nRPM", "m_nGear", "m_flThrottleDisableTime", "m_bInitialHandbrake", "rb" })
        {
            var f = car.GetType().GetField(n, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                ?? typeof(GVehicle).GetField(n, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (f == null) continue;
            object v = f.GetValue(car);
            sb.Append(n).Append('=').Append(v is float fl ? fl.ToString("F2") : v is Object o ? (o ? o.name : "null") : v).Append(' ');
        }
        return sb.ToString();
    }

    static void DumpParts()
    {
        foreach (var t in car.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (!(n.Contains("wheel") || n.Contains("steer") || n.Contains("eyes") || n == "seat" || n.Contains("headlight") || n.Contains("view") ||
                  n.Contains("gun_parent") || n.Contains("col") || n.Contains("muzzle") || n.Contains("leavepoint") || n.Contains("frame") || n == "jalopy" || n == "buggy"))
                continue;
            var lp = car.transform.InverseTransformPoint(t.position);
            var f = car.transform.InverseTransformDirection(t.forward);
            Note($"part {t.name,-34} at {lp.x,6:F2} {lp.y,6:F2} {lp.z,6:F2}  fwd {f.x,5:F2} {f.y,5:F2} {f.z,5:F2}  scale {t.lossyScale.x:F3}");
        }
        Note($"rigidbody mass {body.mass:F0} com {body.centerOfMass:F2} drag {body.linearDamping:F2}/{body.angularDamping:F2}");
        foreach (var w in wheels) Note($"wheel {w.name} r {w.radius:F2} susp {w.suspensionDistance:F2} spring {w.suspensionSpring.spring:F0}/{w.suspensionSpring.damper:F0} mass {w.mass:F0} fwdStiff {w.forwardFriction.stiffness:F2} sideStiff {w.sidewaysFriction.stiffness:F2}");
    }

    static void Stick(float x, float y) => input.rightControllerPrimary2DAxis = new Vector2(x, y);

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
            camera.backgroundColor = new Color(.45f, .6f, .75f);
            camera.fieldOfView = 60;
            camera.nearClipPlane = .02f;
            camera.targetTexture = new RenderTexture(W, H, 24);
            pixels = new Texture2D(W, H, TextureFormat.RGB24, false);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50, 30, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.55f, .55f, .6f);

            input = new GameObject("Input").AddComponent<ControllerInputPoller>();
            ControllerInputPoller.instance = input;
            var player = new GameObject("Player").AddComponent<GTPlayer>();
            GTPlayer.Instance = player;
            player.headCollider = new GameObject("Head").AddComponent<SphereCollider>();
            player.bodyCollider = new GameObject("Body").AddComponent<CapsuleCollider>();
            player.turnParent = new GameObject("Turn");
            player.playerRigidBody = player.gameObject.AddComponent<Rigidbody>();
            player.playerRigidBody.isKinematic = true;
            var tagger = new GameObject("Tagger").AddComponent<GorillaTagger>();
            GorillaTagger.Instance = tagger;
            tagger.offlineVRRig = new GameObject("Rig").AddComponent<VRRig>();
            tagger.bodyCollider = player.bodyCollider;
            player.headCollider.enabled = player.bodyCollider.enabled = false;
            Plugin.Instance = new GameObject("Plugin").AddComponent<Plugin>();

            Box(new Vector3(0, -.5f, 170), new Vector3(300, 1, 440), new Color(.36f, .34f, .3f));
            for (int i = 0; i < 12; i++) Box(new Vector3(i % 2 == 0 ? -1.5f : 1.5f, 0, 30 + i * 2.2f), new Vector3(1.6f, .18f, .5f), new Color(.5f, .45f, .35f));
            Box(new Vector3(0, .55f, 80), new Vector3(14, .3f, 9), new Color(.55f, .5f, .4f), Quaternion.Euler(-13, 0, 0));
            for (int z = 0; z < 200; z += 10) Box(new Vector3(8, .5f, z), new Vector3(.3f, 1, .3f), new Color(.8f, .8f, .2f));

            await HolderScene();
            Object.Destroy(car.gameObject);
            car = null;
            await Step(2);

            foreach (var prefab in Environment.GetEnvironmentVariable("GPHYS_LIVE_HOLDER") == "1" ? Array.Empty<string>() : new[] { "Jalopy_P", "ScoutCar_P" })
            {
                await DriveScene(prefab);
                Object.Destroy(car.gameObject);
                car = null;
                await Step(2);
            }

            File.WriteAllText("live-frames.txt", frames.ToString());
            File.WriteAllText("live-trace.txt", trace.ToString());
            File.WriteAllText("live-report.txt", report.ToString());
            Debug.Log(failures.Count == 0 ? "Vehicles live fixture passed" : "Vehicles live fixture FAILED: " + string.Join("; ", failures));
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

    static StriderBuster Buster(Vector3 at)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/StriderBuster_P.prefab");
        return Object.Instantiate(asset, at, Quaternion.identity).AddComponent<StriderBuster>();
    }

    static void Shot(string name, Vector3 from, Vector3 at, float fov)
    {
        float was = camera.fieldOfView;
        camera.fieldOfView = fov;
        camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
        Snap();
        File.Copy("LiveFrames/f" + (frames - 1).ToString("D5") + ".png", name, true);
        camera.fieldOfView = was;
    }

    // vehicle_jeep_episodic.cpp's radar and cargo hold, on the real prefab with the real buster.
    static async Awaitable HolderScene()
    {
        Note("---- Jalopy radar and holder");
        Stick(0, 0);
        Spawn("Jalopy_P", new Vector3(0, 1.2f, 0), 0f);
        var jalopy = (Jalopy)car;
        chaseCam = false;
        await Seconds(2.5f);
        var pose = car.transform;
        var bracket = FindDeep(pose, "radar"); var screen = FindDeep(pose, "Radar");
        var radar = screen.GetComponent<JalopyRadar>();
        var eyes = FindDeep(pose, "vehicle_driver_eyes").position;
        Expect(bracket.gameObject.activeInHierarchy && screen.gameObject.activeInHierarchy && radar, "a sandbox jalopy has its radar on");
        var housing = bracket.GetComponent<Renderer>().bounds;
        housing.Expand(.03f);
        Note($"screen at {pose.InverseTransformPoint(screen.position):F3}, {screen.lossyScale.x:F3} x {screen.lossyScale.y:F3} m, housing {housing.size:F3}");
        Expect(housing.Contains(screen.position) && screen.lossyScale.x < housing.size.x && screen.lossyScale.y < housing.size.y, "the screen sits inside its housing");
        Expect(Vector3.Dot(screen.forward, screen.position - eyes) > 0f, "the screen faces the driver");
        Expect(radar.Contacts == 0, "nothing out there, nothing on the radar");

        Vector3 middle = pose.GetComponent<Collider>().bounds.center;
        T Dummy<T>(Vector3 at) where T : Component { var g = new GameObject(typeof(T).Name); g.transform.position = at; return g.AddComponent<T>(); }
        var strider = Dummy<Strider>(middle + pose.forward * 28.5f);
        var carried = Dummy<Strider>(middle - pose.forward * 20f);
        carried.CarriedByDropship = true;
        var hunter = Dummy<Hunter>(middle + pose.right * 14.25f);
        var dead = Dummy<Hunter>(middle - pose.right * 14.25f);
        dead.IsDead = true;
        var far = Dummy<Hunter>(middle - pose.right * 500f);
        await Seconds(1.7f);
        Expect(radar.Contacts == 3 && radar.Drawn >= 3, $"radar shows the strider and two living hunters, not the carried or dead one ({radar.Contacts} contacts, {radar.Drawn} drawn)");
        Vector2 ahead = JalopyRadar.Place(strider.transform.position, middle, pose, out _), side = JalopyRadar.Place(hunter.transform.position, middle, pose, out _), edge = JalopyRadar.Place(far.transform.position, middle, pose, out float rim);
        Expect((ahead - new Vector2(0, .5f / 2.15f)).magnitude < .01f && (side - new Vector2(.25f / 2.15f, 0)).magnitude < .01f && (edge - new Vector2(-1 / 2.15f, 0)).magnitude < .01f && rim == 1f,
            $"up is ahead, right is right, far away sticks to the ring ({ahead:F3} {side:F3} {edge:F3})");
        Shot("live-radar.png", Vector3.Lerp(screen.position, eyes, .45f), screen.position, 40f);
        foreach (var gone in new Component[] { strider, carried, hunter, dead, far }) Object.Destroy(gone.gameObject);
        await Seconds(3.2f);
        Expect(radar.Contacts == 0 && radar.Drawn == 0, "contacts fade once they're gone");
        jalopy.InputDisableRadar();
        await Step(2);
        Expect(!bracket.gameObject.activeSelf && !screen.gameObject.activeSelf, "DisableRadar takes the bracket and the screen away");
        jalopy.StripRadar();
        jalopy.InputEnableRadar();
        var quiet = Dummy<Strider>(middle + pose.forward * 28.5f);
        await Seconds(1.7f);
        Expect(bracket.gameObject.activeSelf && radar.Contacts == 0, "a map jalopy can't see striders until it's told to");
        jalopy.InputEnableRadarDetectEnemies();
        await Seconds(1.7f);
        Expect(radar.Contacts == 1, "EnableRadarDetectEnemies finds the strider");
        Object.Destroy(quiet.gameObject);

        // now the basket on the back.
        var anchor = FindDeep(pose, "cargo");
        var basket = FindDeep(pose, "magnusson_holder").GetComponent<SkinnedMeshRenderer>();
        Note($"basket {pose.InverseTransformPoint(basket.bounds.center):F3} size {basket.bounds.size:F3}, anchor {pose.InverseTransformPoint(anchor.position):F3}, drawn {basket.enabled && basket.gameObject.activeInHierarchy}, {basket.sharedMaterial}");
        Expect(basket.enabled && basket.gameObject.activeInHierarchy && Mathf.Abs(basket.bounds.max.y - anchor.position.y) < .05f, "a sandbox jalopy comes with its basket");
        Shot("live-empty.png", anchor.position + new Vector3(.7f, .6f, -1f), anchor.position, 50f);
        var thrown = Buster(anchor.position + Vector3.up * .8f - pose.forward * .3f);
        await Seconds(1.5f);
        Expect(!jalopy.HasCargo, "dropping one on the car doesn't load it");
        Object.Destroy(thrown.gameObject);
        await Step(2);

        var buster = Buster(anchor.position + Vector3.up * 1.3f - pose.forward * .9f);
        var ball = buster.GetComponent<Rigidbody>();
        ball.useGravity = false;
        bool letGo = false;
        buster.GrabbedByPlayer(() => { letGo = true; buster.ReleasedByPlayer(); });
        Vector3 from = ball.position, still = pose.position;
        float carSpeed = 0f;
        for (int i = 0; i < 60 && !jalopy.HasCargo; i++)
        {
            ball.MovePosition(Vector3.Lerp(from, anchor.position, i / 40f));
            await Step();
            carSpeed = Mathf.Max(carSpeed, body.linearVelocity.magnitude);
        }
        Expect(jalopy.HasCargo && letGo && buster.Stowed && !buster.Held && !buster.Litter, $"a held buster goes into the holder (cargo {jalopy.HasCargo}, let go {letGo})");
        Expect(carSpeed < .3f && Vector3.Distance(still, pose.position) < .05f, $"loading it doesn't shove the car ({carSpeed:F2} m/s)");
        await Step();
        float early = Vector3.Distance(buster.transform.position, anchor.position);
        await Seconds(1.1f);
        float late = Vector3.Distance(buster.transform.position, anchor.position);
        Note($"slid from {early * 100f:F1} cm to {late * 100f:F2} cm");
        Expect(late < .005f, "it settles right in the holder");
        Shot("live-close.png", anchor.position + new Vector3(.7f, .6f, -1f), anchor.position, 50f);
        Shot("live-holder.png", anchor.position + new Vector3(1.1f, .9f, -1.6f), anchor.position, 50f);

        car.OnPlayerEnter();
        Stick(0, 1);
        await Seconds(2f);
        float loose = Vector3.Distance(buster.transform.position, anchor.position);
        Stick(0, -1);
        await Seconds(1.2f);
        Stick(0, 0);
        await Seconds(2f);
        car.OnPlayerExit();
        await Seconds(.5f);
        Expect(loose < .01f && jalopy.HasCargo, $"it stays in while driving and when you get out ({loose * 100f:F1} cm)");

        Vector3 behind = anchor.position - pose.forward * 2f + Vector3.up * .5f, front = pose.position + pose.forward * 2.5f + Vector3.up;
        Rigidbody Pull(Vector3 at, Vector3 way) { var ray = new Ray(at, way); Physics.Raycast(ray, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore); return Jalopy.PullCargo(ray, hit); }
        Expect(!Pull(front, (anchor.position - front).normalized) && !Pull(behind, pose.forward + Vector3.right) && jalopy.HasCargo, "no pulling it from the front or while looking away");
        var pulled = Pull(behind, (anchor.position - behind).normalized);
        Expect(pulled == ball && !jalopy.HasCargo && !ball.isKinematic && buster.transform.parent == null, "it comes out for a gravity gun behind the car");
        buster.GrabbedByPlayer(() => buster.ReleasedByPlayer());
        ball.useGravity = false;
        for (int i = 0; i < 24; i++) { ball.MovePosition(anchor.position + Vector3.up * .02f); await Step(); }
        Expect(!jalopy.HasCargo, "the holder doesn't snatch it straight back");
        for (int i = 0; i < 20; i++) { ball.MovePosition(Vector3.Lerp(anchor.position, behind, i / 19f)); await Step(); }
        Expect(Vector3.Distance(ball.position, behind) < .3f && Up > .98f, "and it isn't stuck in the car");
        for (int i = 0; i < 40 && !jalopy.HasCargo; i++) { ball.MovePosition(Vector3.Lerp(behind, anchor.position, i / 25f)); await Step(); }
        Expect(jalopy.HasCargo, "it goes back in after a trip outside");

        // the bomb itself.
        var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.transform.position = new Vector3(30, 1, 0);
        var walker = target.AddComponent<Strider>();
        var said = new List<string>();
        async Awaitable<StriderBuster> Throw(bool dud, Vector3 at, Vector3 way)
        {
            var bomb = Buster(at);
            bomb.dud = dud;
            bomb.Output = said.Add;
            await Step();
            bomb.launchedByPlayer = true;
            bomb.GetComponent<Rigidbody>().linearVelocity = way * 20f;
            await Seconds(.4f);
            return bomb;
        }
        var stuck = await Throw(true, new Vector3(27, 1, 0), Vector3.right);
        Expect(walker.attachedBuster == stuck && string.Join(",", said) == "OnAttachToStrider", "a dud sticks: " + string.Join(",", said));
        stuck.OnDamaged(1f, GTHealth.DamageType.Normal);
        await Step(3);
        Expect(walker.Gibbed == 0 && said.Last() == "OnDetonate" && !stuck, "a dud pops and leaves the strider alone");
        stuck = await Throw(false, new Vector3(27, 1, 0), Vector3.right);
        stuck.OnDamaged(1f, GTHealth.DamageType.Normal);
        Expect(walker.Gibbed == 1, "a real one doesn't");
        await Step(3);
        said.Clear();
        stuck = await Throw(false, new Vector3(27, 1, 0), Vector3.right);
        stuck.OnHitByHunter();
        await Seconds(1f);
        Expect(!stuck && said.Contains("OnShotDown") && walker.Gibbed == 1, "a hunter knocks it off: " + string.Join(",", said));
        said.Clear();
        var missed = await Throw(false, new Vector3(27, 1, 6), Vector3.down);
        Expect(!missed && string.Join(",", said) == "OnShatter", "a miss shatters: " + string.Join(",", said));
        Object.Destroy(target);
        chaseCam = true;
    }

    static async Awaitable DriveScene(string prefab)
    {
        string n = prefab.Replace("_P", "");
        Note("---- " + n);
        Stick(0, 0);
        Spawn(prefab, new Vector3(0, 1.2f, 0), 0f);
        camera.transform.position = car.transform.position + new Vector3(4, 3, -6);
        camera.transform.LookAt(car.transform.position);

        label = n + " settle";
        await Seconds(2.5f);
        DumpParts();
        var seat = car.seatTransform;
        Transform wheelBone = FindDeep(car.transform, "Rig_Buggy.Steer_Wheel");
        Expect(seat, n + " has a seat");
        Vector3 seatLocal = car.transform.InverseTransformPoint(seat.position);
        Vector3 wheelLocal = wheelBone ? car.transform.InverseTransformPoint(wheelBone.position) : Vector3.zero;
        Note($"seat local {seatLocal:F2}, steering wheel local {wheelLocal:F2}, seat forward {car.transform.InverseTransformDirection(seat.forward):F2}");
        Expect(wheelBone && Mathf.Sign(seatLocal.x) == Mathf.Sign(wheelLocal.x) && Mathf.Abs(seatLocal.x - wheelLocal.x) < .25f && seatLocal.z < wheelLocal.z,
            n + " driver seat is behind the steering wheel");
        var fl = FindDeep(car.transform, "Rig_Buggy.Wheel_FL_Rotate"); var rl = FindDeep(car.transform, "Rig_Buggy.Wheel_RL");
        if (fl && rl)
        {
            Vector3 flv = car.transform.InverseTransformPoint(fl.position), rlv = car.transform.InverseTransformPoint(rl.position);
            Vector3 flc = car.transform.InverseTransformPoint(wheels[0].transform.position);
            Note($"visual front-left wheel {flv:F2}, rear-left {rlv:F2}, front-left collider {flc:F2}");
            Expect(flv.z > rlv.z && flv.x < 0f && (new Vector2(flv.x, flv.z) - new Vector2(flc.x, flc.z)).magnitude < .35f, n + " model faces the way it drives (visual wheels over the wheel colliders)");
        }
        Expect(Vector3.Dot(seat.forward, car.transform.forward) > .9f, n + " seat faces the front of the car");
        var eyesT = FindDeep(car.transform, "vehicle_driver_eyes") ?? FindDeep(car.transform, "Rig_Buggy.view");
        Vector3 eyeLocal = eyesT ? car.transform.InverseTransformPoint(eyesT.position) : seatLocal;
        Note($"driver eyes local {eyeLocal:F2}");
        Expect(wheelLocal.z > eyeLocal.z, n + " steering wheel is in front of the driver's eyes");
        Expect(eyeLocal.x < 0f && wheelLocal.x < 0f, n + " driver sits on the left");
        Expect(Mathf.Abs(seatLocal.z - eyeLocal.z) < .3f && Mathf.Abs(seatLocal.x - eyeLocal.x) < .2f, n + " GPhys seat is under the driver's eyes");


        float settledY = car.transform.position.y;
        Note($"settled: grounded {Grounded}/4, worst wheel gap {WheelGap():F3} m, up {Up:F3}, speed {body.linearVelocity.magnitude:F2}");
        Expect(Grounded == 4, n + " rests on all four wheels");
        Expect(WheelGap() < .03f, n + " wheels touch the ground (no hover)");
        DumpTyres = true; var restFit = TyreFit(); DumpTyres = false;
        Note("renderers: " + string.Join(", ", car.GetComponentsInChildren<Renderer>().Select(r => $"{r.name}({r.GetType().Name[0]}{(r.enabled ? "" : " off")})")));
        Note("drawn tyres at rest: " + FitText(restFit));
        Expect(restFit.All(f => Mathf.Abs(f.gap) < .03f), n + " drawn tyres sit on the ground (no visual hover)");
        Expect(Up > .98f && body.linearVelocity.magnitude < .3f, n + " sits level and still when parked");

        chaseCam = false;
        Vector3 eye = seat.position + seat.up * .75f;
        var eyes = FindDeep(car.transform, "vehicle_driver_eyes");
        if (eyes) eye = eyes.position;
        camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(car.transform.forward + Vector3.down * .12f, Vector3.up));
        label = n + " driver view";
        for (int i = 0; i < 30; i++) Snap();
        chaseCam = true;

        car.OnPlayerEnter();
        Expect(car.isPlayerControlling, n + " player is driving");
        label = n + " throttle";
        Vector3 start = car.transform.position;
        float minUp = 1f, maxGap = 0f;
        int airborneFrames = 0;
        Stick(0, 1);
        float startYaw = car.transform.eulerAngles.y;
        float worstTrack = 0f, maxTravel = 0f, minTravel = float.MaxValue; int frame = 0;
        var probe = new GameObject("LateFrameProbe").AddComponent<LateFrameProbe>();
        LateFrameProbe.Each = () =>
        {
            if (frame++ % 3 != 0) return;
            var fit = TyreFit();
            worstTrack = Mathf.Max(worstTrack, fit.Max(f => Mathf.Abs(f.offset)));
            var tyreY = fit[0].offset + (CarAxes(Centre(wheels[0])).y - wheels[0].radius * wheels[0].transform.lossyScale.y);
            maxTravel = Mathf.Max(maxTravel, tyreY); minTravel = Mathf.Min(minTravel, tyreY);
        };
        await Seconds(5f, () => { minUp = Mathf.Min(minUp, Up); if (Grounded == 0) airborneFrames++; });
        LateFrameProbe.Each = null;
        Object.Destroy(probe.gameObject);
        Note($"over the bumps: drawn tyres stray at most {worstTrack * 100f:F1} cm from the suspension, front-left tyre moved {(maxTravel - minTravel) * 100f:F1} cm up and down on the body");
        Expect(worstTrack < .03f, n + " drawn tyres follow the suspension over the bumps");
        Expect(maxTravel - minTravel > .02f, n + " wheels visibly move with the suspension");
        Vector3 travelled = car.transform.position - start;
        float drift = Mathf.DeltaAngle(startYaw, car.transform.eulerAngles.y);
        Note($"straight-line drift: heading changed {drift:F1} deg, sideways {travelled.x:F2} m over {travelled.z:F1} m");
        Expect(Mathf.Abs(drift) < 4f && Mathf.Abs(travelled.x) < 2f, n + " holds a straight line with the stick centred");
        Note($"after 5 s throttle: forward speed {ForwardSpeed:F1} m/s ({ForwardSpeed / .44704f:F0} mph), moved {travelled.magnitude:F1} m, lowest up {minUp:F2}, airborne frames {airborneFrames}");
        Expect(ForwardSpeed > 5f, n + " accelerates under throttle");
        Expect(Vector3.Dot(travelled.normalized, Quaternion.Euler(0, 0, 0) * Vector3.forward) > .9f, n + " drives the way its body faces");
        Expect(minUp > .8f, n + " stays upright while accelerating over the bumps");

        label = n + " ramp";
        Stick(0, 1);
        float rampMinUp = 1f;
        await Seconds(4f, () => rampMinUp = Mathf.Min(rampMinUp, Up));
        await Seconds(2f, () => rampMinUp = Mathf.Min(rampMinUp, Up));
        Note($"after the ramp: lowest up {rampMinUp:F2}, grounded {Grounded}/4");
        Expect(rampMinUp > .3f && Up > .9f, n + " lands the ramp on its wheels");

        label = n + " turn";
        float yaw0 = car.transform.eulerAngles.y, turnMinUp = 1f;
        Stick(1, 1);
        await Seconds(3f, () => turnMinUp = Mathf.Min(turnMinUp, Up));
        float turned = Mathf.Abs(Mathf.DeltaAngle(yaw0, car.transform.eulerAngles.y));
        Note($"turn: yawed {turned:F0} deg, lowest up {turnMinUp:F2}");
        Expect(turned > 45f, n + " turns when steered");
        Expect(turnMinUp > .6f, n + " doesn't roll over in a hard turn");

        Stick(-1, 1);
        await Seconds(2f, () => turnMinUp = Mathf.Min(turnMinUp, Up));
        Expect(turnMinUp > .6f, n + " doesn't roll over turning the other way");

        label = n + " brake";
        Stick(0, -1);
        await Seconds(3f);
        Stick(0, 0);
        await Seconds(2f);
        Note($"stopped: speed {body.linearVelocity.magnitude:F2}, up {Up:F2}, grounded {Grounded}/4, gap {WheelGap():F3}");
        Expect(Up > .95f && Grounded >= 3, n + " ends up parked on its wheels");
        car.OnPlayerExit();
    }
}
