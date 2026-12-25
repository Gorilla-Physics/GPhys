// GPhys - Gorilla Physics
// Video + audio fixture for Gunship_P, Dropship_P and HunterChopper_P.
// GNPC subclasses cannot run in a bare editor project, so each prefab is flown on a scripted path
// past the camera while its AudioSources are driven by copies of the runtime audio rules in
// GunShip.UpdateRotor, DropShip.TakeOverPrefabLoops/UpdateAudio and AttackChopper.UpdateLoopVolumes.
// The engine's own mixer output is captured with AudioRenderer, so the video's sound track is what a
// player standing at the camera would hear. A frame where two audible sources play the same clip,
// or a prefab loop is left playing that the game would have muted, fails the run.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Collections;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public sealed class FlyingVideo : MonoBehaviour
{
    private const string Key = "GPhys.FlyingVideo";
    private const float HU_SHIP = 0.019f;
    private const float HU_HELI = 0.048f;
    private const int FPS = 30;

    private Camera view;
    private RenderTexture output;
    private Texture2D frame;
    private int frameNumber;
    private int subtitleIndex;
    private AssetBundle bundle;
    private readonly List<float> audioSamples = new List<float>();
    private readonly StringBuilder results = new StringBuilder();
    private readonly List<string> failures = new List<string>();
    private int channels = 2;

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
            new GameObject(nameof(FlyingVideo)).AddComponent<FlyingVideo>();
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
                EditorApplication.Exit(1);
                yield break;
            }
            yield return step;
        }
        EditorApplication.Exit(failures.Count == 0 ? 0 : 2);
    }
#endif

    private IEnumerator Record()
    {
        Time.captureFramerate = FPS;
        ConfigureStage();
        bundle = AssetBundle.LoadFromFile(File.ReadAllText("bundle-path.txt").Trim());
        Require(bundle, "The gphys bundle could not be loaded.");

        channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
        Require(AudioRenderer.Start(), "AudioRenderer could not start (audio disabled?)");
        yield return null;

        foreach (var scene in new Func<IEnumerator>[] { GunshipScene, DropshipScene, ChopperScene })
        {
            var run = scene();
            while (run.MoveNext()) yield return run.Current;
        }

        AudioRenderer.Stop();
        WriteWav("Capture/audio.wav");
        results.AppendLine(failures.Count == 0 ? "RESULT PASS" : "RESULT FAIL\n" + string.Join("\n", failures));
        File.WriteAllText("Capture/result.txt", results.ToString());
    }


    private IEnumerator GunshipScene()
    {
        var ship = Spawn("Gunship_P");
        var src = Inventory(ship, "Gunship_P");
        AudioSource rotor = Find(src, "engine_whine_loop1"), exhaust = Find(src, "engine_rotor_loop1"), airBlast = Find(src, "gunship_engine_loop3");
        Require(rotor && exhaust && airBlast, "Gunship_P is missing one of its three loops");
        foreach (var s in src) s.dopplerLevel = 0f;
        exhaust.volume = 0f; airBlast.volume = 0f;

        var weapon = src.FirstOrDefault(s => !s.loop) ?? ship.AddComponent<AudioSource>();
        var cannon = ship.AddComponent<AudioSource>();
        cannon.spatialBlend = weapon.spatialBlend; cannon.rolloffMode = weapon.rolloffMode;
        cannon.minDistance = weapon.minDistance; cannon.maxDistance = weapon.maxDistance;
        cannon.clip = Clip("gunship_weapon_fire_loop6"); cannon.loop = true; cannon.pitch = 0.9f; cannon.playOnAwake = false;
        var managed = new List<AudioSource> { rotor, exhaust, airBlast, cannon, weapon };

        Vector3 a = new Vector3(300, 600, 3000) * HU_SHIP, b = new Vector3(300, 600, -3000) * HU_SHIP;
        int frames = 12 * FPS;
        Vector3 last = a;
        for (int f = 0; f < frames; f++)
        {
            float t = f / (float)FPS;
            Vector3 pos = Vector3.Lerp(a, b, Mathf.SmoothStep(0, 1, f / (float)frames));
            Vector3 vel = (pos - last) * FPS; last = pos;
            ship.transform.position = pos;
            ship.transform.rotation = Quaternion.LookRotation(Vector3.back) * Quaternion.Euler(0, 0, 0);

            float lerp = 1f - Mathf.Exp(-10f / FPS);
            float pitch = Mathf.Clamp(Doppler(pos, vel, HU_SHIP) / 100f, 0.5f, 2.5f);
            exhaust.pitch = Mathf.Lerp(exhaust.pitch, pitch, lerp);
            rotor.pitch = Mathf.Lerp(rotor.pitch, pitch, lerp);
            rotor.volume = Mathf.Lerp(rotor.volume, 1f, lerp);
            Vector3 d = view.transform.position - pos; d.y = 0;
            float dsq = d.sqrMagnitude / (HU_SHIP * HU_SHIP);
            exhaust.volume = Mathf.Lerp(exhaust.volume, Mathf.Clamp01(Mathf.InverseLerp(1800f * 1800f, 900f * 900f, dsq)), lerp);
            airBlast.volume = Mathf.Lerp(airBlast.volume, Mathf.Clamp01(Mathf.InverseLerp(700f * 700f, 600f * 600f, dsq)), lerp);

            if (f == 5 * FPS) { weapon.PlayOneShot(Clip("attack_start2")); }
            if (f == 5 * FPS + 15) cannon.Play();
            if (f == 7 * FPS + 15) { cannon.Stop(); weapon.PlayOneShot(Clip("attack_stop2")); }

            LookAt(pos);
            yield return null; Frame("Combine Gunship flyby (HL2 rotor/exhaust/blast loop rules)", f == 0, src, managed);
        }
        Destroy(ship);
        for (int i = 0; i < FPS / 2; i++) { yield return null; Frame("", false, new List<AudioSource>(), new List<AudioSource>()); }
    }

    private IEnumerator DropshipScene()
    {
        var ship = Spawn("Dropship_P");
        var src = Inventory(ship, "Dropship_P");
        AudioSource far = null, near = null, ground = null;
        var seen = new HashSet<AudioClip>();
        foreach (var s in src)
        {
            if (!s.loop || s.clip == null) continue;
            if (!seen.Add(s.clip)) { s.Stop(); s.enabled = false; continue; }
            switch (s.clip.name)
            {
                case "dropship_engine_distant_loop1": far = s; break;
                case "dropship_engine_near_loop1": near = s; break;
                case "dropship_onground_loop1": ground = s; break;
                default: continue;
            }
            s.dopplerLevel = 0f; s.volume = 0f;
        }
        Require(far && near && ground, "Dropship_P is missing a rotor loop");
        var warn = MakeLoop(ship, "DescendingWarningLoop", "dropship_dropping_pod_loop1", far, 150f);
        var managed = new List<AudioSource> { far, near, ground, warn };

        Vector3 start = new Vector3(-600, 1200, 4000) * HU_SHIP, hover = new Vector3(0, 320, 900) * HU_SHIP, pad = new Vector3(0, 40, 900) * HU_SHIP;
        int frames = 22 * FPS;
        Vector3 last = start;
        float thrust = 1f;
        for (int f = 0; f < frames; f++)
        {
            float t = f / (float)FPS;
            Vector3 pos; float warnTarget = 0f; string stage;
            if (t < 9f) { pos = Vector3.Lerp(start, hover, Mathf.SmoothStep(0, 1, t / 9f)); stage = "approach / level out"; }
            else if (t < 13f) { pos = Vector3.Lerp(hover, pad, Mathf.SmoothStep(0, 1, (t - 9f) / 4f)); warnTarget = 1f; stage = "descend (warning loop)"; }
            else if (t < 17f) { pos = pad; warnTarget = 1f; thrust = Mathf.MoveTowards(thrust, 0.2f, 0.4f / FPS); stage = "touchdown / unloading"; }
            else { pos = Vector3.Lerp(pad, pad + Vector3.up * 1500 * HU_SHIP + Vector3.forward * 1500 * HU_SHIP, Mathf.SmoothStep(0, 1, (t - 17f) / 5f)); thrust = 1f; stage = "liftoff"; }
            Vector3 vel = (pos - last) * FPS; last = pos;
            ship.transform.position = pos;
            ship.transform.rotation = Quaternion.LookRotation(Vector3.back);

            float dist = Mathf.Clamp((view.transform.position - pos).magnitude / HU_SHIP, 1000f, 2500f);
            float nearF = Mathf.InverseLerp(2500f, 1000f, dist);
            float pitch = (Doppler(pos, vel, HU_SHIP) + 0.2f + thrust * 0.8f) / 100f;
            float pl = 1f - Mathf.Exp(-10f / FPS);
            foreach (var s in new[] { far, near, ground }) s.pitch = Mathf.Lerp(s.pitch, pitch, pl);
            Ramp(far, thrust * (1f - nearF), 3f);
            Ramp(near, thrust * nearF, 3f);
            float altitude = pos.y / HU_SHIP;
            Ramp(ground, Mathf.Clamp01(Mathf.InverseLerp(750f, 100f, altitude)), 0.5f);
            Ramp(warn, warnTarget, warnTarget > 0 ? 0.3f : 0f);

            LookAt(pos);
            yield return null; Frame("Combine Dropship: " + stage, f == 0, src.Concat(new[] { warn }).ToList(), managed);
        }
        Destroy(ship);
        for (int i = 0; i < FPS / 2; i++) { yield return null; Frame("", false, new List<AudioSource>(), new List<AudioSource>()); }
    }

    private IEnumerator ChopperScene()
    {
        var ship = Spawn("HunterChopper_P");
        var src = Inventory(ship, "HunterChopper_P");
        AudioSource rotor = null, wash = null;
        var seen = new HashSet<AudioClip>();
        foreach (var s in src)
        {
            if (s.clip == null || !s.loop) continue;
            if (!seen.Add(s.clip)) { s.Stop(); s.enabled = false; continue; }
            if (rotor == null && s.clip.name.Contains("rotor")) rotor = s;
            else if (wash == null && s.clip.name.Contains("wash")) wash = s;
        }
        Require(rotor && wash, "HunterChopper_P is missing its rotor or wash loop");
        rotor.dopplerLevel = 0f; wash.dopplerLevel = 0f; wash.volume = 0f;
        var weapon = new GameObject("WeaponAudio").AddComponent<AudioSource>();
        weapon.transform.SetParent(ship.transform, false);
        weapon.spatialBlend = rotor.spatialBlend; weapon.maxDistance = rotor.maxDistance; weapon.rolloffMode = rotor.rolloffMode; weapon.minDistance = rotor.minDistance;
        var gun = new GameObject("GunFiringLoop").AddComponent<AudioSource>();
        gun.transform.SetParent(weapon.transform, false);
        gun.spatialBlend = rotor.spatialBlend; gun.maxDistance = rotor.maxDistance; gun.rolloffMode = rotor.rolloffMode; gun.minDistance = rotor.minDistance;
        gun.loop = true; gun.playOnAwake = false; gun.volume = 0f; gun.clip = Clip("aheli_weapon_fire_loop3");
        var managed = new List<AudioSource> { rotor, wash, weapon, gun };

        Vector3 a = new Vector3(-1500, 800, 2500) * HU_HELI, hover = new Vector3(60, 400, 160) * HU_HELI, exit = new Vector3(2500, 900, -1500) * HU_HELI;
        int frames = 20 * FPS;
        Vector3 last = a;
        float gunTarget = 0f;
        for (int f = 0; f < frames; f++)
        {
            float t = f / (float)FPS;
            Vector3 pos; string stage;
            if (t < 6f) { pos = Vector3.Lerp(a, hover, Mathf.SmoothStep(0, 1, t / 6f)); stage = "approach"; }
            else if (t < 15f) { pos = hover + new Vector3(Mathf.Sin(t) * 0.5f, Mathf.Sin(t * 1.3f) * 0.3f, 0); stage = t < 8f ? "hover (wash 0.4)" : t < 10f ? "charging (aheli_charge_up)" : t < 12.5f ? "firing (gun loop)" : "mine drop"; }
            else { pos = Vector3.Lerp(hover, exit, Mathf.SmoothStep(0, 1, (t - 15f) / 5f)); stage = "leave"; }
            Vector3 vel = (pos - last) * FPS; last = pos;
            ship.transform.position = pos;
            Vector3 face = t < 15f ? view.transform.position - pos : exit - pos; face.y = 0;
            if (face.sqrMagnitude > 0.01f) ship.transform.rotation = Quaternion.LookRotation(face);

            if (f == 8 * FPS) { weapon.pitch = UnityEngine.Random.Range(0.95f, 1.05f); weapon.PlayOneShot(Clip("aheli_charge_up")); }
            if (f == 10 * FPS) gunTarget = 1f;
            if (f == 12 * FPS + 15) gunTarget = 0f;
            if (f == 13 * FPS) { weapon.pitch = UnityEngine.Random.Range(0.9f, 1.15f); weapon.PlayOneShot(Clip("aheli_mine_drop1"), 0.75f); }

            gun.volume = Mathf.MoveTowards(gun.volume, gunTarget, (1f / FPS) / 0.01f);
            if (gun.volume > 0f) { if (!gun.isPlaying) gun.Play(); } else if (gun.isPlaying) gun.Stop();
            Vector3 groundPoint = new Vector3(pos.x, 0, pos.z);
            bool washing = pos.y < 1024f * HU_HELI && (new Vector3(view.transform.position.x, 0, view.transform.position.z) - groundPoint).magnitude < 256f * HU_HELI;
            wash.volume = Mathf.MoveTowards(wash.volume, washing ? 0.4f : 0f, 0.4f / FPS);
            if (wash.volume > 0f) { if (!wash.isPlaying) wash.Play(); } else if (wash.isPlaying) wash.Stop();
            rotor.pitch = Mathf.Lerp(rotor.pitch, Doppler(pos, vel, HU_HELI) / 100f, 1f - Mathf.Exp(-10f / FPS));

            LookAt(pos);
            yield return null; Frame("Hunter Chopper: " + stage, f == 0, src.Concat(new[] { weapon, gun }).ToList(), managed);
        }
        Destroy(ship);
        for (int i = 0; i < FPS / 2; i++) { yield return null; Frame("", false, new List<AudioSource>(), new List<AudioSource>()); }
    }


    private void ConfigureStage()
    {
        view = new GameObject("Fixture camera").AddComponent<Camera>();
        view.tag = "MainCamera";
        view.transform.position = new Vector3(0, 1.6f, 0);
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = new Color(0.55f, 0.66f, 0.78f);
        view.fieldOfView = 70f;
        view.farClipPlane = 2000f;
        view.gameObject.AddComponent<AudioListener>();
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
        for (int i = -10; i <= 10; i++)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.transform.position = new Vector3(i * 6f, 0.75f, 20f + (i & 3) * 7f);
            post.transform.localScale = new Vector3(0.6f, 1.5f, 0.6f);
            post.GetComponent<Renderer>().sharedMaterial = mat;
        }
        output = new RenderTexture(854, 480, 24);
        frame = new Texture2D(output.width, output.height, TextureFormat.RGB24, false);
    }

    private GameObject Spawn(string prefab)
    {
        string path = bundle.GetAllAssetNames().FirstOrDefault(n => n.EndsWith("/" + prefab.ToLowerInvariant() + ".prefab"));
        Require(path != null, "Missing prefab " + prefab);
        var go = Instantiate(bundle.LoadAsset<GameObject>(path));
        foreach (var body in go.GetComponentsInChildren<Rigidbody>()) body.isKinematic = true;
        foreach (var col in go.GetComponentsInChildren<Collider>()) col.enabled = false;
        go.transform.position = Vector3.one * 9999f;
        return go;
    }

    private List<AudioSource> Inventory(GameObject go, string prefab)
    {
        var list = go.GetComponentsInChildren<AudioSource>(true).ToList();
        results.AppendLine($"== {prefab}: {list.Count} AudioSources");
        foreach (var s in list)
            results.AppendLine($"   {Path(s.transform, go.transform),-40} clip={(s.clip ? s.clip.name : "-"),-34} loop={(s.loop ? 1 : 0)} awake={(s.playOnAwake ? 1 : 0)} vol={s.volume:0.##} maxDist={s.maxDistance:0}");
        return list;
    }

    private static string Path(Transform t, Transform root) => t == root ? root.name : Path(t.parent, root) + "/" + t.name;

    private AudioSource Find(List<AudioSource> list, string clip) => list.FirstOrDefault(s => s.clip && s.clip.name == clip);

    private AudioClip Clip(string name)
    {
        string path = bundle.GetAllAssetNames().FirstOrDefault(n => System.IO.Path.GetFileNameWithoutExtension(n) == name.ToLowerInvariant());
        Require(path != null, "Missing clip " + name);
        return bundle.LoadAsset<AudioClip>(path);
    }

    private AudioSource MakeLoop(GameObject ship, string name, string clip, AudioSource template, float maxDistance)
    {
        var go = new GameObject(name);
        go.transform.SetParent(ship.transform, false);
        var s = go.AddComponent<AudioSource>();
        s.clip = Clip(clip); s.loop = true; s.playOnAwake = false; s.volume = 0f; s.dopplerLevel = 0f;
        s.rolloffMode = AudioRolloffMode.Linear; s.maxDistance = maxDistance;
        s.spatialBlend = template ? template.spatialBlend : 1f;
        return s;
    }

    private static void Ramp(AudioSource s, float target, float seconds)
    {
        s.volume = seconds <= 0f ? target : Mathf.MoveTowards(s.volume, target, (1f / FPS) / seconds);
        if (s.volume > 0f) { if (!s.isPlaying && s.enabled) s.Play(); } else if (s.isPlaying) s.Stop();
    }

    private int Doppler(Vector3 pos, Vector3 vel, float unit)
    {
        Vector3 dir = (view.transform.position - pos).normalized;
        float speedOfSound = 13049f * unit;
        float vt = -Vector3.Dot(vel, dir);
        return Mathf.Clamp(Mathf.RoundToInt(100f / (1f + vt / speedOfSound)), 50, 250);
    }

    private void LookAt(Vector3 target)
    {
        Vector3 aim = Vector3.Lerp(view.transform.position + view.transform.forward * 10f, target, 0.25f);
        view.transform.rotation = Quaternion.Slerp(view.transform.rotation, Quaternion.LookRotation(target - view.transform.position), 0.25f);
    }

    private float Audibility(AudioSource s)
    {
        if (!s || !s.enabled || !s.isPlaying || !s.gameObject.activeInHierarchy) return 0f;
        float d = Vector3.Distance(view.transform.position, s.transform.position);
        float roll = s.spatialBlend <= 0f ? 1f
            : s.rolloffMode == AudioRolloffMode.Linear ? Mathf.Clamp01(Mathf.InverseLerp(s.maxDistance, s.minDistance, d))
            : (d >= s.maxDistance ? 0f : Mathf.Clamp01(s.minDistance / Mathf.Max(d, 0.001f)));
        return s.volume * Mathf.Lerp(1f, roll, s.spatialBlend);
    }

    private void Frame(string title, bool first, List<AudioSource> sources, List<AudioSource> managed)
    {
        CaptureAudio();

        var audible = sources.Where(s => Audibility(s) > 0.01f).ToList();
        foreach (var dup in audible.Where(s => s.clip).GroupBy(s => s.clip).Where(g => g.Count() > 1))
            Fail($"{title} @frame {frameNumber}: clip {dup.Key.name} audible on {dup.Count()} sources");
        foreach (var s in sources.Where(s => s.loop && s.isPlaying && !managed.Contains(s) && s.enabled))
            Fail($"{title} @frame {frameNumber}: unmanaged prefab loop {s.name}/{(s.clip ? s.clip.name : "-")} is playing");

        if (first) Caption(frameNumber, frameNumber + 3 * FPS, title);
        if (frameNumber % 15 == 0)
        {
            string line = string.Join("  ", sources.Where(s => s.isPlaying && s.clip).Select(s => $"{s.clip.name}:{s.volume:0.00}"));
            if (!string.IsNullOrEmpty(line))
                Caption(frameNumber, frameNumber + 15, (first ? "" : title + "\n") + line);
        }

        view.targetTexture = output;
        view.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = output;
        frame.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0, false);
        RenderTexture.active = previous;
        view.targetTexture = null;
        File.WriteAllBytes($"Capture/{frameNumber++:D5}.jpg", frame.EncodeToJPG(88));
    }

    private void CaptureAudio()
    {
        int n = AudioRenderer.GetSampleCountForCaptureFrame();
        if (n <= 0) return;
        using (var buffer = new NativeArray<float>(n * channels, Allocator.Temp))
        {
            AudioRenderer.Render(buffer);
            audioSamples.AddRange(buffer);
        }
    }

    private void WriteWav(string path)
    {
        int rate = AudioSettings.outputSampleRate;
        using (var w = new BinaryWriter(File.Create(path)))
        {
            int bytes = audioSamples.Count * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            float peak = 0f;
            foreach (float v in audioSamples) { peak = Mathf.Max(peak, Mathf.Abs(v)); w.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32767f)); }
            results.AppendLine($"audio: {audioSamples.Count / channels} frames @ {rate} Hz, {channels} ch, peak {peak:0.000}");
            if (peak < 1e-4f) Fail("The captured audio is silent.");
        }
    }

    private void Caption(int start, int end, string label)
    {
        string Timecode(int value) => TimeSpan.FromSeconds(value / (double)FPS).ToString(@"hh\:mm\:ss\,fff");
        File.AppendAllText("Capture/captions.srt", $"{++subtitleIndex}\n{Timecode(start)} --> {Timecode(end)}\n{label}\n\n");
    }

    private void Fail(string message)
    {
        if (failures.Count < 40) failures.Add(message);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
