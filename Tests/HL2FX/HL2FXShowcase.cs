// GPhys - Gorilla Physics
// Video showcase of every HL2FXLibrary effect, run in the authoring copy of GPhysUnity after
// HL2FXAssets.Apply (see Run.ps1). HL2FXLibrary.cs is compiled into this project unchanged, the
// materials come from Prefabs/HL2FX.prefab, and the effects are called the way GunShip.cs calls them
// (muzzle flashes at pewpewpart, the belly cannon at Ilovevore123, sparks where the warning beam
// leaves what it punches through, the smoke trail at exhaustl). A captioned frame sequence is
// written to Capture/ and Run.ps1 turns it into hl2fx-showcase.mp4.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using GPhys.Types;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public sealed class HL2FXShowcase : MonoBehaviour
{
    private const string Key = "GPhys.HL2FXShowcase";
    private const float HU = HL2FXLibrary.HU;
    private const int FPS = 30;

    private Camera view;
    private RenderTexture output;
    private Texture2D frame;
    private int frameNumber, subtitleIndex;
    private readonly List<string> failures = new List<string>();
    private HL2FXLibrary fx;
    private GameObject ship;

#if UNITY_EDITOR
    public static void Begin()
    {
        Directory.CreateDirectory("Capture");
        File.WriteAllText("Capture/captions.srt", "");
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Register()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            new GameObject(nameof(HL2FXShowcase)).AddComponent<HL2FXShowcase>();
        };
    }

    private IEnumerator Start()
    {
        var record = Record();
        while (true)
        {
            object step;
            try
            {
                if (!record.MoveNext()) break;
                step = record.Current;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                File.WriteAllText("Capture/result.txt", "RESULT FAIL\n" + error);
                EditorApplication.Exit(1);
                yield break;
            }
            yield return step;
        }
        File.WriteAllText("Capture/result.txt", failures.Count == 0 ? $"RESULT PASS\nframes {frameNumber}\n" : "RESULT FAIL\n" + string.Join("\n", failures));
        EditorApplication.Exit(failures.Count == 0 ? 0 : 2);
    }

    private IEnumerator Record()
    {
        Time.captureFramerate = FPS;
        ConfigureStage();

        HL2FXLibrary.LoadMaterials(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/HL2FX.prefab"));
        Require(HL2FXLibrary.Ready, "HL2FXLibrary has no materials");
        fx = HL2FXLibrary.Instance;

        var shipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/Gunship_P.prefab");
        Require(shipPrefab != null, "Gunship_P is missing");
        ship = Instantiate(shipPrefab);
        foreach (var body in ship.GetComponentsInChildren<Rigidbody>()) body.isKinematic = true;
        foreach (var col in ship.GetComponentsInChildren<Collider>()) col.enabled = false;
        foreach (var src in ship.GetComponentsInChildren<AudioSource>()) src.enabled = false;
        Require(ship.GetComponentsInChildren<ParticleSystem>(true).Length == 0, "Gunship_P still has Shuriken particle systems");
        var gibs = Find(ship.transform, "gibs");
        if (gibs != null) gibs.gameObject.SetActive(false);
        yield return null;

        foreach (var scene in new Func<IEnumerator>[] { MuzzleScene, CannonScene, SparkScene, SplashScene, AR2Scene, ExplosionScene, DustScene, SmokeScene, RocketTrailScene, TracerScene, RicochetScene, ChopperScene, CanisterScene })
        {
            var run = scene();
            while (run.MoveNext()) yield return run.Current;
            for (int i = 0; i < FPS / 2; i++) { Frame(); yield return null; } // let the last scene's particles die out on camera
        }
    }
#endif


    private IEnumerator MuzzleScene()
    {
        PlaceShip(new Vector3(0, 7, 14), 200f);
        Look(new Vector3(-2.5f, 5.5f, 5f), ShipBone("pewpewpart").position);
        Caption(5 * FPS, "MuzzleFlash_Gunship: effects/gunshipmuzzle (rendermode 8) + muzzle elight, every 0.1 s");
        Transform muzzle = ShipBone("pewpewpart");
        for (int f = 0; f < 5 * FPS; f++)
        {
            if (f % 3 == 0)
                fx.GunshipMuzzleFlash(muzzle, (view.transform.position + Vector3.right * 3f - muzzle.position).normalized);
            Frame();
            yield return null;
        }

        Caption(3 * FPS, "Strider minigun on the gunship mount for scale, with EnergySplash impacts");
        Vector3 target = muzzle.position + new Vector3(-1.5f, -0.5f, -2f);
        Vector3 barrel = (target - muzzle.position).normalized;
        for (int f = 0; f < 3 * FPS; f++)
        {
            if (f % 6 == 0) fx.StriderMuzzleFlash(muzzle, barrel);
            if (f % 6 == 2) fx.EnergySplash(target, -barrel);
            Frame();
            yield return null;
            if (f == 2)
                Require(fx.transform.Find("HL2FX strider_muzzle").GetComponent<MeshFilter>().sharedMesh.vertexCount > 0,
                    "Strider minigun glow did not render");
        }
    }

    private IEnumerator CannonScene()
    {
        PlaceShip(new Vector3(0, 9, 16), 180f);
        Transform belly = ShipBone("Ilovevore123");
        Vector3 ground = new Vector3(belly.position.x, 0f, belly.position.z);
        var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        crate.transform.position = Vector3.Lerp(belly.position, ground, 0.6f);
        crate.transform.localScale = new Vector3(2f, 0.5f, 2f);
        Look(new Vector3(-9f, 3.5f, 4f), Vector3.Lerp(belly.position, ground, 0.5f));
        Caption(3 * FPS, "C_GunshipFX charge: bluelaser1 beam + blueblackflash flare + afterglow dlight; FX_ElectricSpark and FX_EnergySplash where the beam leaves the crate");

        var cannon = fx.CreateGunshipCannon();
        cannon.Start(belly, ground);
        float start = Time.time;
        float nextThink = 0f;
        for (int f = 0; f < 3 * FPS; f++)
        {
            cannon.Target = ground;
            float timeLeft = start + 3f - Time.time;
            if (Time.time >= nextThink)
            {
                nextThink = Time.time + 0.1f;
                Vector3 dir = (ground - belly.position).normalized;
                if (Physics.Raycast(ground, -dir, out RaycastHit exit, (ground - belly.position).magnitude) && exit.collider.gameObject == crate)
                {
                    if (timeLeft <= 2f) fx.EnergySplash(exit.point + dir * (8f * HU), exit.normal);
                    fx.Sparks(exit.point, (int)(3f - timeLeft), (int)(3.5f - timeLeft), exit.normal);
                }
            }
            Frame();
            yield return null;
        }

        cannon.BigShot();
        fx.AR2Explosion(ground + Vector3.up * 0.01f, Vector3.up, 256f);
        Caption(3 * FPS, "GUNSHIP_MSG_BIG_SHOT: beam and flare collapse; AR2Explosion: combinemuzzle1 ground quad + ar2ground2 shafts");
        for (int f = 0; f < 3 * FPS; f++) { Frame(); yield return null; }
        Destroy(crate);
    }

    private IEnumerator SparkScene()
    {
        HideShip();
        Look(new Vector3(0, 1.4f, -3.5f), new Vector3(0, 0.6f, 0));
        for (int mag = 1; mag <= 3; mag++)
        {
            Caption(2 * FPS, $"FX_ElectricSpark magnitude {mag}, trail {mag + 0.5f:0}: effects/spark trails, yellowflare_noz glows, noisesphere puff");
            for (int f = 0; f < 2 * FPS; f++)
            {
                if (f % 6 == 0) fx.Sparks(new Vector3(0, 0.02f, 0), mag, mag, Vector3.up);
                Frame();
                yield return null;
            }
        }
    }

    private IEnumerator SplashScene()
    {
        Look(new Vector3(0, 1.6f, -3f), new Vector3(0, 0.3f, 0));
        Caption(3 * FPS, "FX_EnergySplash: combinemuzzle1_nocull + combinemuzzle2_nocull quads, 8 effects/spark particles");
        for (int f = 0; f < 3 * FPS; f++)
        {
            if (f % 15 == 0) fx.EnergySplash(new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), 0.02f, UnityEngine.Random.Range(-0.4f, 0.4f)), Vector3.up);
            Frame();
            yield return null;
        }
    }

    private IEnumerator AR2Scene()
    {
        Look(new Vector3(0, 3.5f, -9f), new Vector3(0, 0.8f, 0));
        Caption(4 * FPS, "AR2Explosion (radius 256, then 128 at a victim's feet): biased quad and two CFXLine shafts");
        for (int f = 0; f < 4 * FPS; f++)
        {
            if (f == 0) fx.AR2Explosion(new Vector3(0, 0.01f, 0), Vector3.up, 256f);
            if (f == 2 * FPS) fx.AR2Explosion(new Vector3(2f, 0.01f, 1f), Vector3.up, 128f);
            Frame();
            yield return null;
        }
    }

    private IEnumerator ExplosionScene()
    {
        Look(new Vector3(0, 4f, -14f), new Vector3(0, 3f, 0));
        Caption(5 * FPS, "ExplosionCreate: CExplosionOverlay glow + C_BaseExplosionEffect (noisesphere smoke, fire_cloud2, embers, trails, cement flecks)");
        for (int f = 0; f < 5 * FPS; f++)
        {
            if (f == 0) fx.Explosion(new Vector3(0, 3f, 0), 10f);
            if (f == FPS) fx.Explosion(new Vector3(-3f, 4f, 2f), 10f);
            if (f == FPS + 8) fx.Explosion(new Vector3(3f, 2.5f, 1f), 10f);
            if (f == 3 * FPS) fx.Explosion(new Vector3(0, 0.3f, 0), 10f);
            Frame();
            yield return null;
        }
    }

    private IEnumerator DustScene()
    {
        Look(new Vector3(0, 5f, -16f), new Vector3(0, 2f, 0));
        Caption(8 * FPS, "C_AR2Explosion: the dust cloud left by the gunship's death (70 particle_noisesphere, dwell 4-10 s)");
        fx.AR2DustCloud(new Vector3(0, 3f, 0));
        for (int i = 0; i < 6; i++)
            fx.Explosion(new Vector3(UnityEngine.Random.Range(-200f, 200f), UnityEngine.Random.Range(-100f, 200f), UnityEngine.Random.Range(-200f, 200f)) * HU + new Vector3(0, 3f, 0), 10f);
        for (int f = 0; f < 8 * FPS; f++) { Frame(); yield return null; }
    }

    private IEnumerator SmokeScene()
    {
        Transform exhaust = ShipBone("exhaustl");
        var trail = fx.CreateSmokeTrail();
        trail.spawnRate = 48; trail.particleLifetime = 2.5f; trail.startColor = new Color(0.25f, 0.25f, 0.25f);
        trail.startSize = 24; trail.endSize = 128; trail.spawnRadius = 4; trail.minSpeed = 8; trail.maxSpeed = 64; trail.opacity = 0.2f;
        trail.SetLifetime(-1);
        trail.follow = exhaust;

        Look(new Vector3(0, 6f, -10f), new Vector3(0, 8f, 20f));
        Caption(5 * FPS, "C_SmokeTrail at exhaustl after damage: smokegrenade/noisesphere, 24 -> 128, opacity 0.2");
        for (int f = 0; f < 5 * FPS; f++)
        {
            float u = f / (5f * FPS);
            PlaceShip(new Vector3(Mathf.Lerp(-25f, 25f, u), 9f, 26f), 90f);
            Frame();
            yield return null;
        }

        trail.startSize = 64; trail.endSize = 128; trail.opacity = 0.5f;
        Caption(5 * FPS, "BeginCrash: smoke trail 64 -> 128, opacity 0.5");
        for (int f = 0; f < 5 * FPS; f++)
        {
            float u = f / (5f * FPS);
            PlaceShip(new Vector3(Mathf.Lerp(25f, -25f, u), Mathf.Lerp(12f, 5f, u), 22f), -90f + u * 40f);
            Frame();
            yield return null;
        }
        trail.SetLifetime(0.1f);
        for (int f = 0; f < 3 * FPS; f++) { Frame(); yield return null; }
        Require(trail.Removed, "the smoke trail was not removed after SetLifetime( 0.1 )");
    }

    private IEnumerator RocketTrailScene()
    {
        HideShip();
        Look(new Vector3(0, 6f, -20f), new Vector3(0, 5f, 0f));
        var rocket = new GameObject("RocketTrail test rocket");
        var mesh = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(mesh.GetComponent<Collider>());
        mesh.transform.SetParent(rocket.transform, false);
        mesh.transform.localScale = new Vector3(.45f, .45f, .45f);
        Look(new Vector3(0, 5.5f, -19f), new Vector3(0, 5f, 0f));

        var trail = fx.CreateRocketTrail(rocket.transform);
        trail.opacity = 0.2f; trail.spawnRate = 100f; trail.particleLifetime = 0.5f;
        trail.startColor = new Color(0.65f, 0.65f, 0.65f); trail.endColor = new Color(0, 0, 0);
        trail.startSize = 8f; trail.endSize = 32f; trail.spawnRadius = 4f;
        trail.minSpeed = 2f; trail.maxSpeed = 16f; trail.SetLifetime(999f);
        Caption(4 * FPS, "C_RocketTrail (CMissile::CreateSmokeTrail): 8 muzzleflash flares behind the rocket + dust-puff smoke 100/s, 8 -> 32, opacity 0.2");
        for (int f = 0; f < 4 * FPS; f++)
        {
            float u = f / (4f * FPS);
            rocket.transform.SetPositionAndRotation(new Vector3(Mathf.Lerp(-14f, 14f, u), 4.5f + Mathf.Sin(u * Mathf.PI) * 2f, 0f), Quaternion.LookRotation(Vector3.right));
            Frame();
            yield return null;
        }

        trail.bDamaged = true;
        Caption(3 * FPS, "Shot down (m_bDamaged): CEmberEffect flamelets 8 -> 32 spray from the damaged rocket");
        for (int f = 0; f < 3 * FPS; f++)
        {
            float u = f / (3f * FPS);
            rocket.transform.SetPositionAndRotation(new Vector3(Mathf.Lerp(14f, -10f, u), 6f - u * 2.5f, 0f), Quaternion.LookRotation(Vector3.left));
            Frame();
            yield return null;
        }
        trail.SetLifetime(0.1f);
        Destroy(rocket);
        for (int f = 0; f < FPS; f++) { Frame(); yield return null; }
    }

    private IEnumerator TracerScene()
    {
        HideShip();
        Look(new Vector3(-3f, 1.6f, -1.5f), new Vector3(-2f, 1.2f, 10f));
        var types = new[] { HL2FXLibrary.TracerType.Gunship, HL2FXLibrary.TracerType.Helicopter, HL2FXLibrary.TracerType.Airboat, HL2FXLibrary.TracerType.AR2 };
        var speeds = new[] { 35f, 120f, 35f, 135f };
        for (int k = 0; k < types.Length; k++)
        {
            Caption(3 * FPS, $"{types[k]} tracer (CFXDiscreetLine, effects/gunshiptracer) riding a projectile at {speeds[k]} m/s; the tail runs on into the hit");
            var shots = new List<(Transform t, Vector3 v, float hitAt)>();
            for (int f = 0; f < 3 * FPS; f++)
            {
                if (f % 4 == 0 && f < 2 * FPS)
                {
                    var go = new GameObject("projectile");
                    Vector3 from = new Vector3(-12f, 3f, 25f), to = new Vector3(UnityEngine.Random.Range(-1f, 3f), 0f, UnityEngine.Random.Range(4f, 8f));
                    go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                    fx.FollowTracer(go.transform, types[k]);
                    shots.Add((go.transform, (to - from).normalized * speeds[k], Time.time + (to - from).magnitude / speeds[k]));
                }
                for (int i = shots.Count - 1; i >= 0; i--)
                {
                    var (t, v, hitAt) = shots[i];
                    if (Time.time >= hitAt) { if (t) Destroy(t.gameObject); shots.RemoveAt(i); continue; }
                    t.position += v * Time.deltaTime;
                }
                Frame();
                yield return null;
            }
            foreach (var shot in shots) if (shot.t) Destroy(shot.t.gameObject);
        }
    }

    private IEnumerator RicochetScene()
    {
        Look(new Vector3(0, 1.2f, -2.5f), new Vector3(0, 0.8f, 0.8f));
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = new Vector3(0, 1f, 1.2f);
        wall.transform.localScale = new Vector3(4f, 2f, 0.2f);
        Caption(3 * FPS, "RicManager.SpawnRicochet: one small FX_ElectricSpark (magnitude 1, trail 1) out of the struck surface");
        for (int f = 0; f < 3 * FPS; f++)
        {
            if (f % 10 == 0)
            {
                Vector3 p = new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(0.4f, 1.6f), 1.1f);
                fx.Ricochet(p, (f / 10) % 2 == 0 ? Vector3.back : Vector3.forward);
            }
            Frame();
            yield return null;
        }
        Destroy(wall);
    }

    private IEnumerator ChopperScene()
    {
        PlaceShip(new Vector3(0, 7, 14), 200f);
        Transform muzzle = ShipBone("pewpewpart");
        Look(new Vector3(-2.5f, 5.5f, 5f), muzzle.position);
        Caption(3 * FPS, "MuzzleFlash_Chopper: six combinemuzzle1/2 sprites along the barrel + elight (on the gunship's nose for scale)");
        for (int f = 0; f < 3 * FPS; f++)
        {
            if (f % 3 == 0) fx.ChopperMuzzleFlash(muzzle, (view.transform.position + Vector3.right * 3f - muzzle.position).normalized);
            Frame();
            yield return null;
        }
        Caption(2 * FPS, "FX_GunshipMuzzleEffect: the dropship container gun's flash");
        for (int f = 0; f < 2 * FPS; f++)
        {
            if (f % 2 == 0) fx.GunshipMuzzleEffect(muzzle.position);
            Frame();
            yield return null;
        }

        var points = new List<Transform>();
        for (int i = 0; i < 3; i++)
        {
            var d = new GameObject("damage" + i).transform;
            d.SetParent(ship.transform, false);
            d.localPosition = new Vector3((i - 1) * 2.5f, -1.8f, -1f);
            points.Add(d);
            if (i < 2) fx.CreateFireTrail(d).SetLifetime(-1);
            else
            {
                var smoke = fx.CreateSmokeTrail(d);
                smoke.spawnRate = 48; smoke.particleLifetime = 0.5f; smoke.startColor = new Color(0.15f, 0.15f, 0.15f);
                smoke.startSize = 24; smoke.endSize = 80; smoke.spawnRadius = 8; smoke.opacity = 0.2f; smoke.minSpeed = 16; smoke.maxSpeed = 64;
            }
        }
        Look(new Vector3(0, 5f, 4f), new Vector3(0, 7f, 18f));
        Caption(5 * FPS, "Attack chopper AddSmokeTrail: CFireTrail (flamelet1-5 + dust puffs) x2 and a smoke trail");
        for (int f = 0; f < 5 * FPS; f++)
        {
            float u = f / (5f * FPS);
            PlaceShip(new Vector3(Mathf.Lerp(-18f, 18f, u), 8f, 18f), 90f);
            Frame();
            yield return null;
        }
        foreach (var d in points) Destroy(d.gameObject);
    }

    private IEnumerator CanisterScene()
    {
        HideShip();
        var can = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        can.transform.position = new Vector3(0, 0.5f, 6f);
        can.transform.rotation = Quaternion.Euler(30, 0, 10);
        Look(new Vector3(0, 2.5f, -4f), new Vector3(0, 2f, 6f));
        fx.Explosion(can.transform.position, 50f);
        fx.AR2DustCloud(can.transform.position);
        var att = new GameObject("smoke").transform;
        att.SetParent(can.transform, false);
        att.rotation = Quaternion.LookRotation(Vector3.up);
        var trail = fx.CreateSmokeTrail(att);
        trail.spawnRate = 8; trail.particleLifetime = 2f; trail.startColor = new Color(0.7f, 0.7f, 0.7f);
        trail.startSize = 32; trail.endSize = 64; trail.spawnRadius = 8; trail.minSpeed = 0; trail.maxSpeed = 8;
        trail.minDirectedSpeed = 32; trail.maxDirectedSpeed = 64; trail.opacity = 0.35f;
        Caption(7 * FPS, "Headcrab canister: ExplosionCreate + AR2Explosion dust, then the directed smoke trail (32-64 up)");
        for (int f = 0; f < 7 * FPS; f++) { Frame(); yield return null; }
        trail.Remove();
        Destroy(can);
    }


    private void ConfigureStage()
    {
        view = new GameObject("Fixture camera").AddComponent<Camera>();
        view.tag = "MainCamera";
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = new Color(0.55f, 0.66f, 0.78f);
        view.fieldOfView = 70f;
        view.nearClipPlane = 0.05f;
        view.farClipPlane = 2000f;
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.3f;
        sun.transform.rotation = Quaternion.Euler(50, -30, 0);
        RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.5f);
        var groundPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        groundPlane.transform.localScale = Vector3.one * 60f;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        mat.color = new Color(0.33f, 0.36f, 0.3f);
        groundPlane.GetComponent<Renderer>().sharedMaterial = mat;
        output = new RenderTexture(1280, 720, 24);
        frame = new Texture2D(output.width, output.height, TextureFormat.RGB24, false);
    }

    private void PlaceShip(Vector3 pos, float yaw)
    {
        ship.SetActive(true);
        ship.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
    }

    private void HideShip() => ship.SetActive(false);

    private Transform ShipBone(string name)
    {
        var t = Find(ship.transform, name);
        Require(t != null, "Gunship_P has no " + name);
        return t;
    }

    private static Transform Find(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var r = Find(c, name);
            if (r != null) return r;
        }
        return null;
    }

    private void Look(Vector3 from, Vector3 at)
    {
        view.transform.position = from;
        view.transform.rotation = Quaternion.LookRotation(at - from);
    }

    private void Frame()
    {
        view.targetTexture = output;
        view.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = output;
        frame.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0, false);
        RenderTexture.active = previous;
        view.targetTexture = null;
        File.WriteAllBytes($"Capture/{frameNumber++:D5}.jpg", frame.EncodeToJPG(90));
        if (frameNumber % 10 == 0 && fx != null)
        {
            var line = new System.Text.StringBuilder($"{frameNumber}:");
            foreach (var mf in fx.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0)
                    line.Append($" {mf.name}={mf.sharedMesh.vertexCount}{(mf.GetComponent<MeshRenderer>().enabled ? "" : "(off)")}");
            File.AppendAllText("Capture/buckets.txt", line + "\n");
        }
    }

    private void Caption(int frames, string label)
    {
        string Timecode(int value) => TimeSpan.FromSeconds(value / (double)FPS).ToString(@"hh\:mm\:ss\,fff");
        File.AppendAllText("Capture/captions.srt", $"{++subtitleIndex}\n{Timecode(frameNumber)} --> {Timecode(frameNumber + frames)}\n{label}\n\n");
    }

    private void Fail(string message) { if (failures.Count < 40) failures.Add(message); }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
