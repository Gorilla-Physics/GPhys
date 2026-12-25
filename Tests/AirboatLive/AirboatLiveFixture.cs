// The real Airboat and ScoutCar controllers on their real prefabs: is the boat the right way round, does its gun point where
// you look, does it drive where it faces, and does the buggy's tau cannon go off. Pictures land in the fixture folder.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GorillaLocomotion;
using GPhys;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.Objects.Vehicles;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class AirboatLiveFixture
{
    const string Key = "GPhysAirboatLive";
    static readonly StringBuilder report = new();
    static int failed;
    static string error;
    static Camera camera;
    static ControllerInputPoller input;

    public static void Run()
    {
        SessionState.SetBool(Key, true);
        EditorSettings.enterPlayModeOptionsEnabled = false;
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        EditorApplication.EnterPlaymode();
    }

    static AirboatLiveFixture() => EditorApplication.playModeStateChanged += state =>
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
        SessionState.SetBool(Key, false);
        Check();
    };

    static void Expect(bool ok, string what) { report.AppendLine((ok ? "ok   " : "FAIL ") + what); if (!ok) failed++; }

    static async Awaitable Seconds(float s)
    {
        for (int i = Mathf.CeilToInt(s * 30); i > 0; i--)
        {
            await Awaitable.NextFrameAsync();
            if (error != null) throw new Exception(error);
            // the animator only moves bones somebody can see.
            if (watched) Look(watched, new Vector3(3, 3, 6));
        }
    }

    static Transform watched;
    static void Look(Transform at, Vector3 from)
    {
        camera.transform.position = at.TransformPoint(from);
        camera.transform.LookAt(at.position + Vector3.up * .8f);
        camera.Render();
    }

    static void Shot(string name, Transform at, Vector3 from)
    {
        Look(at, from);
        RenderTexture.active = camera.targetTexture;
        var pixels = new Texture2D(900, 600, TextureFormat.RGB24, false);
        pixels.ReadPixels(new Rect(0, 0, 900, 600), 0, 0);
        File.WriteAllBytes(name, pixels.EncodeToPNG());
    }

    static GameObject Spawn(string prefab, Vector3 at, float yaw) => Object.Instantiate(
        AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/BundledAssets/GPhys/Prefabs/{prefab}.prefab"), at, Quaternion.Euler(0, yaw, 0));

    static async void Check()
    {
        try
        {
            Application.logMessageReceived += (msg, st, kind) => { if (kind == LogType.Exception) error = msg + "\n" + st; };
            Time.captureFramerate = 30;
            camera = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.45f, .6f, .75f);
            camera.targetTexture = new RenderTexture(900, 600, 24);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 2f;
            sun.transform.rotation = Quaternion.Euler(50, 30, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.55f, .55f, .6f);
            input = ControllerInputPoller.instance = new GameObject("Input").AddComponent<ControllerInputPoller>();
            var player = GTPlayer.Instance = new GameObject("Player").AddComponent<GTPlayer>();
            player.headCollider = new GameObject("Head").AddComponent<SphereCollider>();
            player.bodyCollider = new GameObject("Body").AddComponent<CapsuleCollider>();
            player.headCollider.enabled = player.bodyCollider.enabled = false;
            player.turnParent = new GameObject("Turn");
            player.playerRigidBody = player.gameObject.AddComponent<Rigidbody>();
            player.playerRigidBody.isKinematic = true;
            var tagger = GorillaTagger.Instance = new GameObject("Tagger").AddComponent<GorillaTagger>();
            tagger.offlineVRRig = new GameObject("Rig").AddComponent<VRRig>();
            tagger.bodyCollider = player.bodyCollider;
            Plugin.Instance = new GameObject("Plugin").AddComponent<Plugin>();
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = Vector3.down * .5f; ground.transform.localScale = new Vector3(400, 1, 400);
            ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = Color.gray };

            await Boat();
            await Tau();
        }
        catch (Exception e) { failed++; report.AppendLine("EXCEPTION " + e); }
        File.WriteAllText("live-report.txt", report.ToString());
        Debug.Log(failed == 0 ? "Airboat live fixture passed" : "Airboat live fixture FAILED");
        EditorApplication.Exit(failed == 0 ? 0 : 2);
    }

    static async Awaitable Boat()
    {
        var before = Spawn("Airboat_P", new Vector3(30, .5f, 0), 0f);
        before.GetComponent<Rigidbody>().isKinematic = true;
        await Seconds(.1f);
        Shot("boat-imported.png", before.transform, new Vector3(3, 3, 6));
        Object.Destroy(before);

        var go = Spawn("Airboat_P", new Vector3(0, 1.2f, 0), 37f);
        var boat = go.AddComponent<Airboat>();
        var t = watched = go.transform;
        await Seconds(2.5f);
        var body = go.GetComponent<Rigidbody>();
        Vector3 Local(string n) => t.InverseTransformPoint(t.FindBone(n).position);
        Expect(Local("Airboat.Pontoon_R").x > 0 && Local("Airboat.Weapon_Yaw").x > 0 && Local("Airboat.Pontoon_L").x < 0, $"the gun and right pontoon are on the right (gun {Local("Airboat.Weapon_Yaw"):F2})");
        Expect(Local("Airboat.Propeller_Solid").z < 0 && Local("muzzle").z > 0, "the propeller is behind and the gun points ahead");
        Expect(t.up.y > .995f && Mathf.Abs(t.right.y) < .02f, $"it sits level (up {t.up.y:F4}, lean {t.right.y:F4})");
        Expect(Physics.OverlapSphere(t.FindBone("Airboat.Propeller_Solid").position, .01f).Any(c => c.transform.IsChildOf(t)), "the propeller is inside the hull box");
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            Expect(r.bounds.Contains(r.name == "Weapon_reference" ? t.FindBone("Airboat.Weapon_Yaw").position : r.bounds.center) && r.bounds.size.magnitude < 12f, $"{r.name} bounds follow it {r.bounds.size:F1}");
        Shot("boat-front.png", t, new Vector3(3, 3, 6));
        Shot("boat-back.png", t, new Vector3(-3, 3, -6));

        var aim = typeof(Airboat).GetMethod("AimGunAt", BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (var way in new[] { new Vector3(0, 0, 1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(1, .4f, 0), new Vector3(.3f, .6f, 1), new Vector3(-.3f, -.3f, 1) })
        {
            var gun = t.FindBone("Airboat.Weapon_Yaw"); var muzzle = t.FindBone("muzzle"); var breech = t.FindBone("gun");
            Vector3 want = t.TransformDirection(way.normalized);
            aim.Invoke(boat, new object[] { breech.position + want * 400f, .02f });
            await Seconds(.1f);
            float off = Vector3.Angle(muzzle.position - breech.position, want);
            Expect(off < 2f, $"gun aims at {way} ({off:F2} degrees off)");
            if (way.x == 1 && way.z == 0) Shot("boat-aim-right.png", t, new Vector3(3, 3, 6));
        }

        boat.OnPlayerEnter();
        Vector3 nose = t.forward, start = t.position;
        input.leftControllerPrimary2DAxis = new Vector2(0, 1);
        await Seconds(2f);
        Expect(Vector3.Dot((t.position - start).normalized, nose) > .97f && (t.position - start).magnitude > 3f, $"forward goes the way the nose points ({(t.position - start).magnitude:F1} m)");
        Expect(t.up.y > .95f, "and it stays flat");
        Vector3 was = t.forward;
        input.rightControllerPrimary2DAxis = new Vector2(1, 0);
        await Seconds(1f);
        float turned = Vector3.SignedAngle(was, t.forward, Vector3.up);
        Expect(turned > 10f, $"steering right turns right ({turned:F0} degrees)");
        input.leftControllerPrimary2DAxis = input.rightControllerPrimary2DAxis = Vector2.zero;
        // over it goes, all the way and most of the way.
        foreach (float roll in new[] { 180f, 120f })
        {
            body.position = new Vector3(0, 2.5f, 0); body.rotation = Quaternion.Euler(0, 0, roll);
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            await Seconds(6f);
            Expect(t.up.y > .9f, $"gets back up after a {roll:F0} degree roll (up {t.up.y:F2})");
        }
        body.linearVelocity = Vector3.zero;
        boat.OnPlayerExit();
        Expect(!boat.isPlayerControlling, "you can get out");
        boat.ForceLeave();
        watched = null;
        Object.Destroy(go);
        await Seconds(.2f);
    }

    static void ForceLeave(this Airboat boat) { GPhysGorTag.Vehicle = null; GPhysGorTag.isInVehicle = false; }

    static async Awaitable Tau()
    {
        var go = Spawn("ScoutCar_P", new Vector3(0, 1.2f, 0), 0f);
        var car = go.AddComponent<ScoutCar>();
        car.seatTransform = go.transform.FindBone("Seat");
        await Seconds(2f);
        var shots = ShootLibrary.Instance.Shots;
        shots.Clear();
        camera.transform.SetPositionAndRotation(car.seatTransform.position + Vector3.up, go.transform.rotation);

        DesktopMouse.Left = true; await Seconds(.5f); DesktopMouse.Left = false;
        Expect(shots.Count == 0, "the cannon is quiet with nobody in the car");
        car.OnPlayerEnter();
        await Seconds(.3f);
        DesktopMouse.Left = true; await Seconds(1f); DesktopMouse.Left = false;
        Expect(shots.Count >= 4 && shots.All(s => s.type == BulletType.Tau), $"left click fires ({shots.Count} shots in a second)");
        Expect(shots.All(s => s.ignored.Contains(go.transform) && s.networked), "shots leave the car alone and other players hear about them");
        Expect(shots.All(s => Vector3.Angle(s.to - s.from, go.transform.forward) < 5f), "shots go where you look");
        await Seconds(.5f); shots.Clear();
        input.rightControllerIndexFloat = 1f; await Seconds(.5f); input.rightControllerIndexFloat = 0f;
        Expect(shots.Count >= 2, $"the VR trigger fires ({shots.Count})");
        await Seconds(.5f); shots.Clear();
        DesktopMouse.Right = true; await Seconds(1f);
        Expect(shots.Count == 0 && car.tauCannon.IsCharging(), "right click charges");
        DesktopMouse.Right = false; await Seconds(.2f);
        Expect(shots.Count == 1 && !car.tauCannon.IsCharging(), "letting go fires the charge");
    }
}
