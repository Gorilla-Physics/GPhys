using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GPhys;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public class HL2EffectsFixture : MonoBehaviour
{
    const float HU = HL2FXLibrary.HU;
    const int W = 320, H = 240, Columns = 5, Rows = 5;
    static readonly string[] Rig = { "spark", "combinemuzzle1_nocull", "combinemuzzle2_nocull", "combinemuzzle2", "yellowflare_noz", "muzzleflash1",
        "light_glow02_add_noz", "fire_cloud2", "particle_noisesphere", "particle_smokegrenade", "fleck_cement1", "fleck_cement2" };
    static readonly string[] Clear = { "splash1", "splash2", "splash3", "splashwake1", "slime1", "bubble", "fleck_glass1", "fleck_glass2", "fleck_wood1", "fleck_wood2" };
    static readonly string[] Bright = { "strider_muzzle", "tesla_glow", "combinemuzzle2_dark", "light_glow02", "orangelight1", "orangecore2" };

    static HL2FXLibrary FX => HL2FXLibrary.Instance;
    int passed, cell;
    Camera view;
    RenderTexture target;
    Texture2D sheet;

#if UNITY_EDITOR
    public static void Begin()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        new GameObject("fixture").AddComponent<HL2EffectsFixture>();
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
        EditorApplication.isPlaying = true;
    }
#endif

    void Start()
    {
        Application.logMessageReceived += (message, stack, type) => { if (type == LogType.Exception) Finish("FAIL " + message + "\n" + stack, 1); };
        Application.targetFrameRate = 72;
        StartCoroutine(Run());
    }

    static void Finish(string message, int code)
    {
        File.WriteAllText("result.txt", message);
        EditorApplication.Exit(code);
    }

    static void Require(bool ok, string message) { if (!ok) throw new Exception(message); }

    static Texture2D Sprite(string name)
    {
        string path = $"sprites/{name.Replace("_nocull", "").Replace("_add_noz", "").Replace("_noz", "")}.png";
        if (!File.Exists(path)) return Texture2D.whiteTexture;
        var texture = new Texture2D(2, 2);
        texture.LoadImage(File.ReadAllBytes(path));
        return texture;
    }

    static int Quads(string sprite)
    {
        var made = FX.transform.Find("HL2FX " + sprite);
        return made ? made.GetComponent<MeshFilter>().sharedMesh.vertexCount / 4 : -1;
    }

    static Bounds Extent(string sprite) => FX.transform.Find("HL2FX " + sprite).GetComponent<MeshFilter>().sharedMesh.vertices
        .Aggregate(new Bounds(FX.transform.Find("HL2FX " + sprite).GetComponent<MeshFilter>().sharedMesh.vertices[0], Vector3.zero), (all, v) => { all.Encapsulate(v); return all; });

    void Shoot()
    {
        view.targetTexture = target;
        view.Render();
        RenderTexture.active = target;
        sheet.ReadPixels(new Rect(0, 0, W, H), cell % Columns * W, (Rows - 1 - cell / Columns) * H);
        cell++;
    }

    // plays one, takes its picture partway and checks the sprites it should have used.
    IEnumerator Show(string name, float at, float distance, Action play, params string[] sprites)
    {
        view.transform.position = new Vector3(0f, distance * .3f, -distance);
        view.transform.LookAt(new Vector3(0f, distance * .12f, 0f));
        play();
        float until = Time.time + at;
        while (Time.time < until) yield return null;
        yield return null;
        Shoot();
        foreach (var sprite in sprites) Require(Quads(sprite) > 0, $"{name} never drew {sprite} ({Quads(sprite)}).");
        passed++;
        // wait for it to be gone, so the next picture is only of the next one.
        until = Time.time + 6f;
        while (Time.time < until && FX.GetComponentsInChildren<MeshFilter>().Any(f => f.sharedMesh.vertexCount > 0)) { yield return null; view.Render(); }
        Require(Time.time < until, name + " never finished.");
    }

    IEnumerator Run()
    {
        RenderSettings.ambientLight = Color.white * .8f;
        var add = Shader.Find("Legacy Shaders/Particles/Additive");
        var blend = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        var rig = new GameObject("rig");
        foreach (var name in Rig)
        {
            var part = new GameObject(name);
            part.transform.SetParent(rig.transform);
            bool clear = name.StartsWith("fleck") || name.StartsWith("particle");
            part.AddComponent<MeshRenderer>().sharedMaterial = new Material(clear ? blend : add) { mainTexture = Sprite(name) };
        }
        rig.SetActive(false);
        HL2FXLibrary.AddSprite("splash2", Sprite("splash2"), false);
        HL2FXLibrary.LoadMaterials(rig, Sprite("lgtning"));

        // none of the bundle sprites yet. an old bundle shouldn't break anything.
        FX.WaterSplash(Vector3.zero, Vector3.up, 8f);
        FX.StriderBlood(Vector3.zero, Vector3.up, 4f);
        FX.BoltStuck(Vector3.zero, false);
        yield return null;
        HL2FXLibrary.AddSprite("splash2", null, false);
        Require(Quads("splash2") == -1, "A missing sprite still made a material.");
        passed++;

        foreach (var name in Clear) HL2FXLibrary.AddSprite(name, Sprite(name), false);
        foreach (var name in Bright) HL2FXLibrary.AddSprite(name, Sprite(name), true);

        view = new GameObject("cam") { tag = "MainCamera" }.AddComponent<Camera>();
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = new Color(.16f, .19f, .24f);
        view.nearClipPlane = .02f;
        target = new RenderTexture(W, H, 24);
        sheet = new Texture2D(W * Columns, H * Rows);

        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.localScale = new Vector3(40f, 1f, 40f);
        floor.transform.position = Vector3.down * .5f;
        floor.GetComponent<Renderer>().enabled = false;
        Physics.SyncTransforms();
        var top = Vector3.up * .02f;

        yield return Show("bullet splash", .1f, 1.6f, () => FX.WaterSplash(top, Vector3.up, 8f), "splash2", "splashwake1");
        yield return Show("big splash", .15f, 5f, () => FX.WaterSplash(top, Vector3.up, 32f), "splash2", "splashwake1");
        yield return Show("bubbles", .3f, 2f, () => FX.Bubbles(new Vector3(-.6f, .1f, 0f), new Vector3(.6f, .1f, 0f), 40, 1f), "bubble");
        yield return Show("water explosion", .25f, 12f, () => FX.WaterExplosion(new Vector3(0f, .1f, 0f), .5f, 100f), "splash2", "splash3", "splashwake1");
        yield return Show("hunter blood", .12f, 9f, () => FX.StriderBlood(Vector3.up, Vector3.up, 4f), "slime1");
        yield return Show("thumper dust", .4f, 9f, () => FX.ThumperDust(top, 128f), "particle_smokegrenade", "particle_noisesphere");
        yield return Show("manhack sparks", .1f, 3f, () => FX.SparkFan(Vector3.up * .6f, Vector3.right), "spark");
        yield return Show("ar2 impact", .05f, 1.5f, () => FX.AR2Impact(new Vector3(0f, .3f, 0f), Vector3.back), "combinemuzzle2_nocull");
        yield return Show("airboat impact", .01f, 1.5f, () => FX.AirboatGunImpact(new Vector3(0f, .3f, 0f), Vector3.back), "spark");
        yield return Show("concrete", .12f, 1.5f, () => FX.BulletImpact(new Vector3(0f, .3f, 0f), Vector3.back, HL2FXLibrary.Surface.Concrete), "particle_noisesphere");
        yield return Show("wood", .12f, 1.5f, () => { for (int i = 0; i < 4; i++) FX.BulletImpact(new Vector3(0f, .3f, 0f), Vector3.back, HL2FXLibrary.Surface.Wood); }, "fleck_wood1");
        yield return Show("glass", .12f, 1.5f, () => { for (int i = 0; i < 6; i++) FX.BulletImpact(new Vector3(0f, .3f, 0f), Vector3.back, HL2FXLibrary.Surface.Glass); }, "fleck_glass1");
        yield return Show("mega bomb", .1f, 12f, () => FX.MegaBomb(Vector3.up * 2f), "fire_cloud2");
        yield return Show("rocket shot down", .01f, 5f, () => FX.RocketShotDown(Vector3.up), "light_glow02_add_noz");
        yield return Show("bolt stuck", .3f, 1.5f, () => FX.BoltStuck(Vector3.up * .4f, true), "light_glow02");

        yield return Show("dissolve", .4f, 4f, () => StartCoroutine(Burn()), "combinemuzzle2", "spark", "lgtning");

        var gun = new GameObject("muzzle").transform;
        gun.position = new Vector3(-1f, .5f, 0f);
        yield return Show("gravgun launch", .03f, 3f, () => FX.GravGunLaunch(gun, new Vector3(1f, .8f, 0f)), "orangelight1", "orangecore2");
        var prong = new GameObject("prong").transform;
        prong.position = new Vector3(-.7f, .7f, 0f);
        yield return Show("gravgun hold", .02f, 1.8f, () => { for (int i = 0; i < 3; i++) FX.GravGunHold(prong, gun); }, "orangelight1");

        var bolt = new GameObject("bolt").transform;
        bolt.position = new Vector3(-1.5f, .4f, 0f);
        var glow = FX.CreateBoltGlow(bolt, Vector3.right);
        yield return Show("bolt in flight", .1f, 2.5f, () => StartCoroutine(Fly(bolt, glow)), "muzzleflash1");

        var body = new GameObject("core").transform;
        body.position = Vector3.up * .5f;
        body.rotation = Quaternion.Euler(0f, 90f, 0f);
        var core = FX.CreateEnergyCore(body, 1f);
        yield return null; yield return null; view.Render();
        Require(Quads("strider_muzzle") == 0, "The citadel core runs before anything turns it on.");
        yield return Show("core charging", .9f, 2.5f, () => { core.Charge(1f); StartCoroutine(Later(1f, () => core.Stop(0f))); }, "strider_muzzle");
        yield return Show("core discharging", .4f, 2.5f, () => { core.Discharge(); StartCoroutine(Later(.6f, () => core.Stop(.3f))); }, "strider_muzzle", "combinemuzzle2", "combinemuzzle2_dark");
        core.Remove();

        yield return Bubbles();
        yield return Water();
        yield return Shells(floor);

        sheet.Apply();
        File.WriteAllBytes("effects.png", sheet.EncodeToPNG());
        Finish($"PASS {passed} hl2 effect cases", 0);
    }

    static IEnumerator Later(float seconds, Action then) { yield return new WaitForSeconds(seconds); then(); }

    static IEnumerator Burn()
    {
        for (float t = 0f; t < .6f; t += Time.deltaTime)
        {
            FX.DissolveGlow(new Vector3(UnityEngine.Random.Range(-.3f, .3f), UnityEngine.Random.Range(.2f, 1.6f), 0f), 6f, .8f);
            if (Time.frameCount % 12 == 0) FX.DissolveArc(Vector3.up * .6f, UnityEngine.Random.Range(0f, 360f), false);
            yield return null;
        }
    }

    static IEnumerator Fly(Transform bolt, HL2FXLibrary.BoltGlow glow)
    {
        for (float t = 0f; t < .3f; t += Time.deltaTime) { bolt.position += Vector3.right * (10f * Time.deltaTime); yield return null; }
        glow.Remove();
    }

    IEnumerator Bubbles()
    {
        FX.Bubbles(new Vector3(-1f, 0f, 0f), new Vector3(1f, .9f, 0f), 100, 1f);
        for (float until = Time.time + 1.2f; Time.time < until;)
        {
            yield return null;
            view.Render();
            if (Quads("bubble") > 0) Require(Extent("bubble").max.y < 1.05f, "Bubbles float out of the water: " + Extent("bubble").max.y);
        }
        Require(Quads("bubble") == 0, "Bubbles outlived the water.");
        passed++;
    }

    IEnumerator Water()
    {
        var pool = new GameObject("pool");
        pool.transform.position = new Vector3(0f, 5f, 0f);
        pool.AddComponent<BoxCollider>().size = new Vector3(4f, 2f, 4f);
        pool.GetComponent<BoxCollider>().isTrigger = true;
        var volume = pool.AddComponent<GPhysWaterVolume>();
        volume.water = pool.AddComponent<GorillaLocomotion.Swimming.WaterVolume>();
        Plugin.Instance.allWaterVolumes.Add(null);
        Plugin.Instance.allWaterVolumes.Add(volume);
        Physics.SyncTransforms();

        Require(WaterEffects.Inside(new Vector3(0f, 5f, 0f), out float top) && Mathf.Abs(top - 6f) < .001f, "Water has no top.");
        Require(!WaterEffects.Inside(new Vector3(0f, 7f, 0f), out _), "The air counts as water.");
        Require(WaterEffects.Enters(new Vector3(-1f, 7f, 0f), new Vector3(1f, 3f, 0f), out var at) && (at - new Vector3(-.5f, 6f, 0f)).magnitude < .001f, "A shot clean through the pool goes in at the wrong place.");
        Require(!WaterEffects.Enters(new Vector3(0f, 5f, 0f), new Vector3(0f, 7f, 0f), out _), "A shot leaving the water splashes.");
        Require(!WaterEffects.Enters(new Vector3(9f, 7f, 0f), new Vector3(9f, 3f, 0f), out _), "A shot that missed the pool splashes.");
        passed++;

        GSounds.Played.Clear();
        for (int i = 0; i < 12; i++) WaterEffects.Bullet(new Vector3(0f, 7f, 0f), new Vector3(0f, 5f, 0f));
        view.transform.position = new Vector3(0f, 7f, -4f);
        yield return null; yield return null; view.Render();
        Require(Quads("splash2") > 0 && Quads("bubble") == 0, "Twelve pellets should splash, and nobody is under there to see bubbles.");
        Require(GSounds.Played.Count == 1, "Twelve pellets made " + GSounds.Played.Count + " sounds.");
        var head = new GameObject("head").AddComponent<SphereCollider>();
        head.transform.position = new Vector3(0f, 5f, -1f);
        GorillaLocomotion.GTPlayer.Instance = new GorillaLocomotion.GTPlayer { headCollider = head };
        for (int i = 0; i < 12; i++) WaterEffects.Bullet(new Vector3(0f, 7f, 0f), new Vector3(0f, 4.2f, 0f));
        yield return null; yield return null; view.Render();
        Require(Quads("bubble") > 0, "No bubbles with your head under water.");
        Destroy(head.gameObject); Destroy(pool);
        GorillaLocomotion.GTPlayer.Instance = null;
        passed++;
    }

    IEnumerator Shells(GameObject floor)
    {
        foreach (ShellCasing.Kind kind in Enum.GetValues(typeof(ShellCasing.Kind)))
        {
            GSounds.Played.Clear();
            ShellCasing.Eject(kind, Vector3.up, Vector3.forward, Vector3.up, Vector3.zero, null, null, new Material(Shader.Find("Unlit/Color")));
            var shell = FindFirstObjectByType<ShellCasing>();
            var mesh = shell.GetComponent<MeshFilter>().sharedMesh;
            Require(mesh.bounds.size.z is > .015f and < .04f, "That is not the size of a casing: " + mesh.bounds.size);
            yield return null; yield return null;
            Require(shell.transform.position.x > 0f, "It ejects out of the left side.");
            float low = 1f, left = Time.time + 2.5f;
            while (shell && Time.time < left) { low = Mathf.Min(low, shell.transform.position.y); yield return null; }
            Require(!shell, "The casing never went away.");
            Require(low > -.01f && low < .05f, "The casing went through the floor or never landed: " + low);
            Require(GSounds.Played.Any(s => s.StartsWith(kind == ShellCasing.Kind.Shotgun ? "shotgun_shell" : "pl_shell")), "The casing landed quietly.");
        }
        for (int i = 0; i < 200; i++) ShellCasing.Eject(ShellCasing.Kind.Rifle, Vector3.up, Vector3.forward, Vector3.up, Vector3.zero, null, null, null);
        Require(FindObjectsByType<ShellCasing>(FindObjectsSortMode.None).Length <= 48, "Casings pile up.");
        passed++;
    }
}
