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

using GPhys;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Lua;
using MoonSharp.Interpreter;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class LuaFixture
{
    public static void Begin()
    {
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode) new GameObject("fixture").AddComponent<LuaFixtureRunner>();
        };
        EditorApplication.EnterPlaymode();
    }
}

public class LuaFixtureRunner : MonoBehaviour
{
    readonly List<string> failures = new List<string>();
    int passed;
    string root, addons;
    float began;

    void Check(bool ok, string what)
    {
        if (ok) passed++;
        else failures.Add(what);
    }

    bool Said(string text) => LuaLog.Lines.Any(l => l != null && l.Contains(text));

    void Is(string code, string want)
    {
        LuaLog.Lines.Clear();
        GLua.Instance.RunString(code);
        string got = string.Join(" | ", LuaLog.Lines);
        Check(got.Contains(want), $"{code}\n      wanted: {want}\n      got: {got}");
    }

    void Start()
    {
        began = Time.realtimeSinceStartup;
        StartCoroutine(Guarded(Run()));
    }

    IEnumerator Guarded(IEnumerator run)
    {
        while (true)
        {
            object now;
            try { if (!run.MoveNext()) break; now = run.Current; }
            catch (Exception e) { failures.Add(e.ToString()); break; }
            if (Time.realtimeSinceStartup - began > 200) { failures.Add("took too long"); break; }
            yield return now;
        }
        File.WriteAllText(Path.Combine(root, "result.txt"), (failures.Count == 0 ? $"PASS ({passed} ok{notes})" : $"FAIL ({passed} ok, {failures.Count} bad)\n  - " + string.Join("\n  - ", failures)));
        EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
    }

    void Write(string name, string code)
    {
        string path = Path.Combine(addons, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, code);
    }

    void Touch(string name, string code)
    {
        Write(name, code);
        File.SetLastWriteTimeUtc(Path.Combine(addons, name), DateTime.UtcNow.AddSeconds(5));
    }

    IEnumerator Run()
    {
        root = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "LuaOutput");
        BepInEx.Paths.PluginPath = Path.Combine(root, "plugins");
        BepInEx.Paths.ConfigPath = Path.Combine(root, "config");
        addons = Path.Combine(BepInEx.Paths.PluginPath, "GPhysPlugins");
        Directory.CreateDirectory(addons);
        Directory.CreateDirectory(BepInEx.Paths.ConfigPath);
        Plugin.Instance = new GameObject("Plugin").AddComponent<Plugin>();
        var player = new GameObject("Player").AddComponent<GorillaLocomotion.GTPlayer>();
        GorillaLocomotion.GTPlayer.Instance = player;
        var tagger = player.gameObject.AddComponent<GorillaTagger>();
        GorillaTagger.Instance = tagger;
        tagger.bodyCollider = tagger.headCollider = player.gameObject.AddComponent<SphereCollider>();
        tagger.rigidbody = player.gameObject.AddComponent<Rigidbody>();
        tagger.rigidbody.isKinematic = true;
        player.transform.position = new Vector3(0, 1, 0);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "floor";
        floor.transform.localScale = new Vector3(80, 1, 80);
        floor.transform.position = Vector3.down * .5f;

        Language();
        yield return null;
        CSharp();
        yield return null;
        Sandbox();
        yield return null;
        // -Only World or -Only Possession, for when thats the bit youre working on.
        if (Environment.GetEnvironmentVariable("GPHYS_LUA_ONLY") == "World")
        {
            notes += ", only the world half";
            PluginLoader.LoadPluginsFromDirectory(addons, Plugin.Instance);
            var only = World(player);
            while (only.MoveNext()) yield return only.Current;
            yield break;
        }
        if (Environment.GetEnvironmentVariable("GPHYS_LUA_ONLY") == "Possession")
        {
            notes += ", only possession";
            var only = Possession(player);
            while (only.MoveNext()) yield return only.Current;
            yield break;
        }
        var addonsRun = AddonLife();
        while (addonsRun.MoveNext()) yield return addonsRun.Current;
        var cube = Cube(player);
        while (cube.MoveNext()) yield return cube.Current;
        var ridden = Possession(player);
        while (ridden.MoveNext()) yield return ridden.Current;
        var asking = Permission();
        while (asking.MoveNext()) yield return asking.Current;
        var packs = Packs(player);
        while (packs.MoveNext()) yield return packs.Current;
        var baggage = Baggage();
        while (baggage.MoveNext()) yield return baggage.Current;
        var world = World(player);
        while (world.MoveNext()) yield return world.Current;
    }

    void Put(string name, byte[] bytes)
    {
        string path = Path.Combine(addons, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, bytes);
    }

    static byte[] Beep(int samples)
    {
        var made = new MemoryStream();
        var w = new BinaryWriter(made);
        w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + samples * 2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(8000); w.Write(16000); w.Write((short)2); w.Write((short)16);
        w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(samples * 2);
        for (int i = 0; i < samples; i++) w.Write((short)(Mathf.Sin(i * .3f) * 9000));
        return made.ToArray();
    }

    static byte[] Paint(int width, int height, Color color)
    {
        var picture = new Texture2D(width, height);
        picture.SetPixels(Enumerable.Repeat(color, width * height).ToArray());
        picture.Apply();
        return picture.EncodeToPNG();
    }

    // folders as addons, and the pictures, sounds and models that come along. loose first, then the same thing packed.
    IEnumerator Baggage()
    {
        var plugin = Plugin.Instance;
        Write("toybox/main.lua", @"
ADDON = { Name = 'Toybox' }
using helper
print('toybox', Help(), assets.Read('words.json'), assets.Read('stuff/deep.txt'))
local t = assets.Load('textures/crate.png', Texture2D)
print('picture', t.width, t.height, assets.Load('textures/crate', Texture2D) == t, assets.Load('textures/crate.png', Sprite) ~= nil)
print('sound', assets.Load('beep', AudioClip).samples, sound.Exists('beep.wav'))
sound.Play('beep.wav', Vector(0, 1, 0))
crate = assets.Spawn('crate', Vector(30, 2, 30), { Mass = 5 })
crate.name = 'my crate'
local r = crate:GetComponentInChildren(MeshRenderer)
print('model', r.bounds.size.x, #r.sharedMaterials)
print('list', table.concat(assets.Find('crate*'), ','))
print('missing', assets.Exists('nah.png'), pcall(assets.Load, 'broken.png', Texture2D))
concommand.Add('again', function() print('again', assets.Load('beep', AudioClip).samples) end)
local ENT = { Type = 'npc', Model = 'crate.obj', Texture = 'stuff/crate.png' }
scripted_ents.Register(ENT, 'Crate Guy')
");
        Write("toybox/helper.lua", "function Help() return 'helped' end print('helper ran')");
        Write("toybox/_draft.lua", "print('should never run')");
        Write("toybox/data/score.txt", "nope");
        Write("toybox/words.json", "{ \"a\": 1 }");
        Write("toybox/stuff/deep.txt", "deep");
        Write("toybox/virus.exe", "MZ");
        Write("toybox/broken.png", "not a picture");
        Write("toybox/models/crate.obj", "mtllib crate.mtl\nv 0 0 0\nv 2 0 0\nv 2 1 0\nv 0 1 0\nvt 0 0\nvt 1 0\nvt 1 1\nvt 0 1\nusemtl wood\nf 1/1 2/2 3/3 4/4\nusemtl paint\nf -4/1 -1/4 -2/3\n");
        Write("toybox/models/crate.mtl", "newmtl wood\nKd 1 1 1\nmap_Kd C:/somebody/textures/crate.png\nnewmtl paint\nKd 1 0 0\n");
        Put("toybox/textures/crate.png", Paint(8, 4, Color.green));
        Put("toybox/stuff/crate.png", Paint(2, 2, Color.blue));
        Put("toybox/beep.wav", Beep(800));
        Write("gmod_style/lua/init.lua", "ADDON = { Name = 'Gmod Style' } include('two.lua') print('gmod style', assets.Read('info.txt'))");
        Write("gmod_style/lua/two.lua", "print('two')");
        Write("gmod_style/info.txt", "from above");
        Write("several/one/init.lua", "print('several one')");
        Write("several/two/init.lua", "print('several two')");

        string toybox = Path.Combine(addons, "toybox");
        IEnumerator Look(string how, string path)
        {
            string said = how + ": " + string.Join(" | ", LuaLog.Lines);
            Check(plugin.customPlugins.Count(p => p.PluginName == "Toybox") == 1 && GLua.Addons.Any(a => a.Path == path && !a.Failed && a.FileName == "toybox"), "one addon, " + said);
            Check(LuaLog.Lines.Count(l => l.Contains("helper ran")) == 1 && !Said("should never run"), "scripts, " + said);
            Check(Said("toybox\thelped\t{ \"a\": 1 }\tdeep"), "words, " + said);
            Check(Said("picture\t8\t4\ttrue\ttrue"), "picture, " + said);
            Check(Said("sound\t800\ttrue"), "sound, " + said);
            Check(Said("model\t2\t2"), "model, " + said);
            Check(Said("list\tmodels/crate.mtl,models/crate.obj,stuff/crate.png,textures/crate.png"), "list, " + said);
            Check(Said("missing\tfalse\tfalse") && Said("isnt really a picture"), "missing, " + said);
            var crate = GameObject.Find("my crate");
            var renderer = crate ? crate.GetComponentInChildren<MeshRenderer>() : null;
            Check(renderer && renderer.sharedMaterials[0].mainTexture is Texture2D { width: 8 } && renderer.sharedMaterials[1].color == Color.red, "the .mtl, " + said);
            if (renderer)
            {
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                Check(mesh.normals.All(n => n.z > .99f || n.z < -.99f) && mesh.bounds.min.x == -2 && mesh.normals[0].z > .99f, "obj faces +z, unity has the same side out: " + mesh.normals[0]);
            }
            var guy = plugin.SpawnObjectWithName("Crate Guy", new Vector3(30, 0, 20), Quaternion.identity);
            Check(guy && guy.GetComponentInChildren<MeshRenderer>().material.mainTexture is Texture2D { width: 2 }, "Model and Texture on an npc, " + string.Join(" | ", LuaLog.Lines));
            yield return null;
        }

        LuaLog.Lines.Clear();
        PluginLoader.Refresh(plugin);
        Check(Said("gmod style\tfrom above") && Said("two"), "scripts in lua/, the rest next to it: " + string.Join(" | ", LuaLog.Lines));
        Check(Said("several one") && Said("several two") && !GLua.Addons.Any(a => a.FileName == "several"), "a folder of addons is still several");
        var loose = Look("folder", toybox);
        while (loose.MoveNext()) yield return loose.Current;

        // a new sound counts as saving
        LuaLog.Lines.Clear();
        Put("toybox/beep.wav", Beep(400));
        File.SetLastWriteTimeUtc(Path.Combine(toybox, "beep.wav"), DateTime.UtcNow.AddSeconds(5));
        yield return new WaitForSeconds(1.4f);
        Check(Said("sound\t400\ttrue"), "changing a file reloads it: " + string.Join(" | ", LuaLog.Lines));
        LuaLog.Lines.Clear();
        yield return new WaitForSeconds(1.4f);
        Check(!Said("reloading"), "but only once");
        Put("toybox/beep.wav", Beep(800));

        // off and on, as a folder
        PluginLoader.SetLuaAddonEnabled(toybox, false, plugin);
        yield return null;
        yield return null;
        Check(!GameObject.Find("my crate") && !plugin.customSpawnables.ContainsKey("Crate Guy") && GLuaAddon.IsDisabled(toybox), "off takes everything with it");
        PluginLoader.Refresh(plugin);
        Check(!GLua.Addons.Any(a => a.Path == toybox), "and it stays off");
        PluginLoader.SetLuaAddonEnabled(toybox, true, plugin);

        LuaLog.Lines.Clear();
        GConsole.Instance.OnCommandEntered("lua_pack toybox");
        yield return null;
        string pack = Path.Combine(addons, "toybox.gpa");
        Check(Said("packed 3 scripts and 8 other files") && Said("left out: virus.exe") && GLuaAddon.IsDisabled(toybox), "lua_pack says what it did: " + string.Join(" | ", LuaLog.Lines));
        Check(!System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(pack)).Contains("concommand"), "its squeezed");
        var packed = Look("pack", pack);
        while (packed.MoveNext()) yield return packed.Current;
        GConsole.Instance.OnCommandEntered("lua_unpack toybox");
        Check(File.ReadAllBytes(Path.Combine(addons, "_toybox", "textures", "crate.png")).SequenceEqual(File.ReadAllBytes(Path.Combine(toybox, "textures", "crate.png"))) && File.ReadAllText(Path.Combine(addons, "_toybox", "helper.lua")).Contains("helped"), "lua_unpack gets it all back: " + string.Join(" | ", LuaLog.Lines));
        LuaLog.Lines.Clear();
        GConsole.Instance.OnCommandEntered("lua_unpack toybox");
        Check(Said("there already is"), "and doesnt write over anything");

        // half a download, then gone
        var whole = File.ReadAllBytes(pack);
        Put("toybox.gpa", whole.Take(whole.Length - 20).ToArray());
        File.SetLastWriteTimeUtc(pack, DateTime.UtcNow.AddSeconds(9));
        yield return new WaitForSeconds(1.4f);
        Check(Said("broken or only half there"), "half a pack: " + string.Join(" | ", LuaLog.Lines));
        File.Delete(pack);
        PluginLoader.Refresh(plugin);
        Check(!GLua.Addons.Any(a => a.Path == pack), "deleted means gone");

        // unity's own bundles can carry anything, so they ask
        Write("carrier/a.lua", "print('carrier ran', assets.Exists('x'))");
        Put("carrier/stuff.bundle", new byte[] { 1, 2, 3 });
        LuaLog.Lines.Clear();
        PluginLoader.Refresh(plugin);
        var ask = Question("carrier");
        Check(ask != null && ask.Uses.Any(u => u.What.Contains("bundle") && u.Risk == GLuaRisk.AnyCode) && !Said("carrier ran"), "a bundle needs a yes");
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "carrier"), false, plugin);

        string extras = Path.Combine(root, "extras"), code = "ADDON = { Name = 'Extras' }";
        foreach (string file in Directory.GetFiles(extras))
        {
            Put("extras/" + Path.GetFileName(file), File.ReadAllBytes(file));
            if (!file.EndsWith(".bundle")) code += $" print('{Path.GetFileName(file)}', assets.Load('{Path.GetFileName(file)}', AudioClip).length > 0.05)";
        }
        bool bundled = File.Exists(Path.Combine(extras, "stuff.bundle"));
        if (bundled) code += " local all = assets.Find('') print('inside', all[4], assets.Load(all[4]) ~= nil)";
        Write("extras/go.lua", code);
        GConsole.Instance.OnCommandEntered("lua_pack extras");
        LuaLog.Lines.Clear();
        if (bundled) Question("extras").Yes();
        PluginLoader.Refresh(plugin);
        foreach (string file in Directory.GetFiles(extras))
            if (!file.EndsWith(".bundle")) Check(Said(Path.GetFileName(file) + "\ttrue"), $"{Path.GetFileName(file)} out of a pack: " + string.Join(" | ", LuaLog.Lines));
        Check(!bundled || LuaLog.Lines.Any(l => l.StartsWith("inside\tassets/") && l.EndsWith("true")), "a bundle opens once you said yes: " + string.Join(" | ", LuaLog.Lines));
        notes += $", extras: {string.Join(" ", Directory.GetFiles(extras).Select(Path.GetFileName))}";
        foreach (string left in new[] { "toybox", "gmod_style", "several", "_toybox" }) Directory.Delete(Path.Combine(addons, left), true);
        PluginLoader.Refresh(plugin);
        Check(!GLua.Addons.Any(a => a.FileName == "one" || a.FileName == "gmod_style" || a.FileName == "lua"), "deleted folders are gone too");
    }

    string Refused(string code)
    {
        LuaLog.Lines.Clear();
        Check(GLua.Instance.RunString(code) == null && LuaLog.Lines.Count > 0, $"this should have been an error: {code}");
        return string.Join(" | ", LuaLog.Lines);
    }

    // explosions, effects, assets and all the little helpers.
    IEnumerator World(GorillaLocomotion.GTPlayer player)
    {
        Is("return math.Approach(1, 5, 2), math.Approach(5, 1, 9), math.Remap(5, 0, 10, 0, 100), math.Sign(-3)", "3\t1\t50\t-1");
        Is("return ColorRGB(255, 0, 0).r, Angle(0, 90, 0).eulerAngles.y, tobool('false'), tobool(1)", "1\t90\tfalse\ttrue");
        Is("local t = table.Merge({a = 1, b = {c = 1}}, {b = {d = 2}}) return t.a, t.b.c, t.b.d, table.KeyFromValue({x = 4}, 4)", "1\t1\t2\tx");
        Is("local t = table.Add({1, 2}, {3}) table.RemoveByValue(t, 1) return table.concat(table.Reverse(t), ','), #table.Shuffle({1, 2, 3}), table.concat(table.Map(table.Filter({1, 2, 3, 4}, function(v) return v > 2 end), function(v) return v * 2 end), ',')", "3,2\t3\t6,8");
        Is("local o = '' for k, v in SortedPairs({b = 2, a = 1, c = 3}) do o = o .. k .. v end for k in SortedPairs({5, 6, 7}, true) do o = o .. k end return o", "a1b2c3321");
        Is("return '[' .. string.Trim('  hi there ') .. ']', string.Replace('a.b.c', '.', '-'), string.Left('hello', 2), string.Right('hello', 2), string.FormatTime(75)", "[hi there]\ta-b-c\the\tlo\t01:15");
        Is("return tostring(util.GroundAt(Vector(26, 5, 26)).y), util.GroundAt(Vector(900, 5, 0)), util.CanSee(Vector(20, 1, 20), Vector(21, 1, 20)), util.CanSee(Vector(20, 1, 20), Vector(20, -3, 20))", "0\tnil\ttrue\tfalse");
        Is("local t = util.TraceSphere(Vector(39.9, 5, 20), Vector(39.9, -5, 20), .5) return t.Hit, t.Distance > 4.4 and t.Distance < 4.6", "true\ttrue");
        Is("local t = util.TraceSphere(Vector(40.3, 5, 20), Vector(40.3, -5, 20), .5) local l = util.TraceLine(Vector(40.3, 5, 20), Vector(40.3, -5, 20)) return t.Hit, l.Hit", "true\tfalse");
        if (!GorillaTagger.Instance.offlineVRRig)
        {
            GorillaTagger.Instance.offlineVRRig = new GameObject("rig").AddComponent<VRRig>();
            GorillaTagger.Instance.offlineVRRig.transform.SetParent(player.transform, false);
        }
        Is("return player.GetAll()[1]:IsLocal(), #player.GetAll(), LocalPlayer():IsOnGround(), LocalPlayer():IsValid()", "true\t1\ttrue\ttrue");
        GTHealth.Instance.currentHealth = 50;
        Is("LocalPlayer():Heal(20) LocalPlayer():Vibrate(true) return LocalPlayer():Health()", "70");
        Check(GorillaTagger.Buzzes == 1, "Vibrate");
        Is("gphys.Caption('hello') return input.Stick(true).x, input.IsMouseDown(1)", "0\tfalse");
        Is("return draw.ToScreen(Vector(0, 0, 0)), draw.TextSize('x').x", "0");
        Refused("input.IsMouseDown(9)");

        // shooting somebody else, whose rig hangs off the same root as yours
        var family = new GameObject("everybody").transform;
        var above = player.transform.parent;
        player.transform.SetParent(family, true);
        GPhys.PhysNetwork.PhysNetworking.Sent.Clear();
        var bob = new GameObject("bob", typeof(SphereCollider)).AddComponent<VRRig>();
        bob.transform.SetParent(family, false);
        bob.transform.position = new Vector3(-30, 5, 30);
        Physics.SyncTransforms();
        GTHealth.Instance.currentHealth = 70;
        Is("local t = gphys.Shoot(Vector(-30, 8, 30), Vector(0, -1, 0), { Damage = 20 }) return t.Entity.name, LocalPlayer():Health()", "bob\t70");
        var sent = GPhys.PhysNetwork.PhysNetworking.Sent;
        Check(sent.SequenceEqual(new[] { "shot me 20 True" }), "and bob gets hurt, by you: " + string.Join(", ", sent));
        // no collider to hit, like the real ones
        sent.Clear();
        bob.Creator = new Photon.Realtime.Player { UserId = "bob" };
        bob.headMesh = new GameObject("head");
        bob.headMesh.transform.SetParent(bob.transform, false);
        bob.GetComponent<Collider>().enabled = false;
        GlobalPlayerManager.Instance.ActiveRigs.Add(bob);
        Is("local t = gphys.Shoot(Vector(-30, 8, 30), Vector(0, -1, 0), { Damage = 7 }) return t.Entity.name, t.Hit, t.Distance", "bob\ttrue\t3");
        Check(sent.SequenceEqual(new[] { "shot bob 7 True" }), "found without a collider: " + string.Join(", ", sent));
        sent.Clear();
        Is("return gphys.Shoot(Vector(-30, 8, 30), Vector(0, -1, 0), { Range = 2 }).Hit", "false");
        Is("return gphys.Shoot(Vector(-30, -3, 30), Vector(0, 1, 0)).Entity.name", "floor");
        Is("return gphys.Shoot(Vector(-30, 8, 30), Vector(0, -1, 0), { Ignore = gphys.Shoot(Vector(-30, 8, 30), Vector(0, -1, 0)).Entity }).Entity.name", "floor");
        Check(sent.Count == 1, "out of range, behind a floor and ignored are all misses: " + string.Join(", ", sent));
        sent.Clear();
        Write("ridden.lua", "scripted_ents.Register({ Type = 'npc', Health = 40 }, 'Ridden')");
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "ridden.lua"), true, Plugin.Instance);
        var ridden = GPhys.PhysNetwork.PhysNetworking.Ridden = Plugin.Instance.SpawnObjectWithName("Ridden", new Vector3(-36, 0, 36), Quaternion.identity).GetComponent<GNPC>();
        yield return null;
        Is("gphys.Shoot(Vector(-30, 8, 30), Vector(0, -1, 0), { Damage = 5 }) return 1", "1");
        Check(ridden.CurrentHealth == 35 && sent.Count == 0, "shooting somebody in an npc hurts the npc");
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "ridden.lua"), false, Plugin.Instance);
        GPhys.PhysNetwork.PhysNetworking.Ridden = null;
        DecalSystem.Holes = 0;
        GlobalPlayerManager.Instance.ActiveRigs.Clear();
        sent.Clear();
        Is("local at = LocalPlayer():GetPos() gphys.Shoot(at + Vector(0, 3, 0), Vector(0, -1, 0), { Damage = 20 }) return LocalPlayer():Health()", "50");
        GTHealth.Instance.currentHealth = 70;
        player.transform.SetParent(above, true);
        Destroy(family.gameObject);

        // explosions
        var blasts = ExplosionLibrary.Blasts;
        var stock = ExplosionLibrary.Instance.GetExplosionData("Default");
        Is("gphys.Explode(Vector(500, 0, 0)) gphys.Explode(Vector(500, 0, 0), { Damage = 25, Radius = 3 }) gphys.Explode(Vector(500, 0, 0), { Damage = 25, Gib = true, HurtPlayer = false, HurtNPCs = false, Effect = 'vortigaunt_hand_glow', Volume = 0 }) gphys.Explode(Vector(500, 0, 0), { Type = 'Big' }) return 'ok'", "ok");
        Check(blasts.Count == 4 && blasts[0].Data.DamageAmount == 90 && blasts[0].Data.ExplosionRadius == 12 && blasts[0].Data.IsLethal && blasts[0].Npcs, "a plain Explode should stay how it was");
        Check(blasts[1].Data.DamageAmount == 25 && blasts[1].Data.ExplosionRadius == 3 && !blasts[1].Data.IsLethal && blasts[1].Data.DamagePlayer, "Damage and Radius");
        Check(blasts[2].Data.IsLethal && !blasts[2].Data.DamagePlayer && !blasts[2].Npcs && blasts[2].Data.SourceEffect == "vortigaunt_hand_glow" && blasts[2].Data.AudioVolume == 0, "the rest of the explosion options");
        Check(blasts[3].Data.ExplosionRadius == 1200, "Type should bring its own radius");
        Check(stock.DamageAmount == 90 && stock.ExplosionRadius == 12 && stock.IsLethal && stock.DamagePlayer && stock.SourceEffect == null, "options must not leak into everybody else's explosions");
        Check(Refused("gphys.Explode(Vector(0, 0, 0), { Dmg = 5 })").Contains("Damage"), "a typo should list the real names");
        Refused("gphys.Explode(Vector(0, 0, 0), { Damage = 'lots' })");
        Refused("gphys.Explode(Vector(0, 0, 0), { Damage = 0/0 })");
        Refused("gphys.Explode(Vector(0, 0, 0), { Type = 'Nuke' })");
        Refused("gphys.Explode(Vector(0, 0, 0), { Effect = 'not_real' })");
        Check(blasts.Count == 4, "a refused explosion shouldnt go off");

        // an npc that blows itself up whenever it gets hurt. without the queue this never comes back.
        blasts.Clear();
        ExplosionLibrary.Deepest = 0;
        HL2FXLibrary.Ready = true;
        Write("boomer.lua", @"
ADDON = { Name = 'Boomer' }
scripted_ents.Register({ Type = 'npc', Health = 100, OnTakeDamage = function(self) gphys.Explode(self:GetPos(), { Damage = 30, Radius = 5 }) end }, 'Boomer')
gphys.Explode(Vector(700, 0, 0), { Damage = 1, Delay = .3 })
lamp = effects.Light(Vector(0, 9, 0), Color(1, 0, 0), 4)
hum = sound.Play('hum', Vector(0, 9, 0), { Loop = true, Pitch = 2, Volume = .5 })
glow = effects.Play('burning_gib_01', Vector(0, 9, 0))
smoke = effects.Trail('smoke', lamp)
");
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "boomer.lua"), true, Plugin.Instance);
        var lamp = GameObject.Find("lua light")?.GetComponent<Light>();
        var hum = GameObject.Find("lua sound")?.GetComponent<AudioSource>();
        Check(lamp && lamp.range == 4 && lamp.color.r == 1, "effects.Light");
        Check(hum && hum.loop && hum.pitch == 2 && hum.volume == .5f && hum.spatialBlend == 1, "a looping sound");
        Check(blasts.Count == 0, "Delay should wait");
        var boomer = Plugin.Instance.SpawnCustomObject("Boomer", new Vector3(30, 0, 30), Quaternion.identity);
        yield return new WaitForSeconds(.5f);
        Check(blasts.Count == 1 && blasts[0].At.x == 700, $"Delay should go off by itself, {blasts.Count} did");
        blasts.Clear();
        boomer.GetComponent<GNPC>().TakeDamage(5, "me");
        yield return new WaitForSeconds(.5f);
        Check(blasts.Count >= 3 && blasts.Count < 8 && ExplosionLibrary.Deepest == 1, $"exploding while exploding should wait a frame, {blasts.Count} blasts {ExplosionLibrary.Deepest} deep");
        var particle = SourceEffects.Played.Last();
        var trail = HL2FXLibrary.Instance.Last;
        Check(particle.Name == "burning_gib_01" && !particle.Stopped, "effects.Play");
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "boomer.lua"), false, Plugin.Instance);
        yield return null;
        Check(!lamp && !hum && particle.Stopped && trail.Removed, "switching an addon off should take its lights, sounds and effects with it");

        // effects
        HL2FXLibrary.Did.Clear();
        Is("for _, n in ipairs(effects.GetAll()) do if n ~= 'burning_gib_01' and n ~= 'vortigaunt_hand_glow' then effects.Play(n, Vector(0, 5, 0)) end end return #effects.GetAll()", "12");
        Check(HL2FXLibrary.Did.Count == 9 && BloodSystem.Splashes == 1, "every classic effect should do something: " + string.Join(",", HL2FXLibrary.Did));
        Is("cube = GameObject.CreatePrimitive(PrimitiveType.Cube) cube.name = 'stuck' cube.transform.position = Vector(10, 3, 10) cube:AddComponent(Rigidbody).useGravity = false e = effects.Play('vortigaunt_hand_glow', cube) local was = e:IsPlaying() e:Stop() return was, e:IsPlaying(), effects.Exists('sparks'), effects.Exists('nah')", "true\tfalse\ttrue\tfalse");
        Check(SourceEffects.Played.Last().On.name == "stuck", "an effect on a thing should stick to it");
        Refused("effects.Play('nah', Vector(0, 0, 0))");
        Refused("effects.Trail('glitter', cube)");
        Is("beam = effects.Beam(cube, Vector(0, 5, 0), { Seconds = 0, Color = Color(1, 0, 0), Width = .1 }) effects.Beam(Vector(0, 0, 0), Vector(0, 5, 0)) return beam:IsPlaying()", "true");
        var line = FindObjectsOfType<GPhys.Types.Objects.Beam>().FirstOrDefault(b => b.beamInfo.m_flLife == 0);
        Check(line && line.GetComponent<LineRenderer>() && Vector3.Distance(line.GetComponent<LineRenderer>().GetPosition(0), new Vector3(10, 3, 10)) < .01f, "a beam should start at the thing");
        Is("local t = util.TraceLine(Vector(20, 5, 20), Vector(20, -5, 20)) effects.BulletHole(t) effects.BulletHole(util.TraceLine(Vector(0, 50, 0), Vector(0, 60, 0))) return IsValid(effects.Decal(t, Texture2D.whiteTexture)), effects.Decal(util.TraceLine(Vector(0, 50, 0), Vector(0, 60, 0)), Texture2D.whiteTexture)", "true\tnil");
        Check(DecalSystem.Holes == 1 && DecalSystem.Last == Texture2D.whiteTexture, "decals");
        Is("effects.Shake(Vector(0, 0, 0)) effects.Flash(Color(1, 1, 1)) effects.Blood(Vector(0, 0, 0), 1, Color(0, 1, 0)) return IsValid(effects.Fire(Vector(0, 0, 0)))", "true");
        Check(GlobalEffects.ScreenEffects.Shakes == 1 && GlobalEffects.ScreenEffects.Flashes == 1, "shake and flash");
        yield return new WaitForSeconds(.4f);
        Check(FindObjectsOfType<GPhys.Types.Objects.Beam>().Length == 1, "a short beam should be gone by now");
        Is("beam:Stop() return beam:IsPlaying() or 'off'", "");
        yield return null;
        Is("return beam:IsPlaying()", "false");

        // doing things to things
        Is("gphys.Push(cube, Vector(0, 0, 4)) gphys.Freeze(cube) local f = cube:GetComponent(Rigidbody).isKinematic gphys.Freeze(cube, false) gphys.Ignite(cube) local on = gphys.IsOnFire(cube) gphys.Extinguish(cube) return f, on, gphys.IsOnFire(cube)", "true\ttrue\tfalse");
        Is("other = GameObject.CreatePrimitive(PrimitiveType.Cube) other.transform.position = Vector(10, 6, 10) other:AddComponent(Rigidbody) local w = gphys.Weld(cube, other) gphys.NoCollide(cube, other) return w.connectedBody.gameObject == other, Physics.GetIgnoreCollision(cube:GetComponent(Collider), other:GetComponent(Collider))", "true\ttrue");
        Refused("gphys.Weld(cube, cube)");
        Refused("gphys.Dissolve(LocalPlayer())");
        int holes = DecalSystem.Holes;
        player.transform.position = new Vector3(0, 1, 0); // out of the line of fire
        Physics.SyncTransforms();
        Is("local t = gphys.Shoot(Vector(20, 5, 20), Vector(0, -1, 0), { Damage = 5, Tracer = Color(1, 1, 0) }) return t.Hit, t.Entity.name", "true\tfloor");
        Check(DecalSystem.Holes == holes + 1, "a bullet should leave a hole");
        var victim = new GameObject("victim", typeof(BoxCollider)).AddComponent<LuaDummy>();
        victim.transform.position = new Vector3(-20, 3, -20);
        yield return null;
        Physics.SyncTransforms();
        Is("gphys.Shoot(Vector(-20, 8, -20), Vector(0, -1, 0), { Damage = 35, Attacker = 'Bob' }) local n = ents.GetNearestNPC(Vector(-20, 3, -21), 5) return n.CurrentHealth, n.lastAttacker, #ents.FindInBox(Vector(-22, 1, -22), Vector(-18, 5, -18)), ents.GetNearestNPC(Vector(-20, 3, -20), 5, n)", "65\tBob\t1\tnil");
        Is("async(function(a) print('one', a) wait(.05) print('two') error('three') end, 'x') return 'started'", "one\tx | started");
        LuaLog.Lines.Clear();
        yield return new WaitForSeconds(.3f);
        Check(Said("two") && Said("three"), "async and wait: " + string.Join(" | ", LuaLog.Lines));

        // the real bundle
        Is("return assets.Exists('anything'), #assets.Find('a')", "false\t0");
        Refused("assets.Load('anything')");
        string built = Environment.GetEnvironmentVariable("GPHYS_BUNDLE");
        if (!File.Exists(built)) { notes += ", no bundle to test assets with"; yield break; }
        var bundle = Plugin.Instance.AssetBundle = AssetBundle.LoadFromFile(built);
        Check(bundle, "the built bundle should open");
        Is("return assets.Load('Materials/Pistol/vr_pistol.png').width > 0, assets.Exists('vr_pistol'), assets.Exists('assets/bundledassets/gphys/materials/pistol/vr_pistol.png'), assets.Exists('wrong/vr_pistol.png')", "true\ttrue\ttrue\tfalse");
        Is("return assets.Load('plastic_barrel_break2').length > 0, sound.Exists('plastic_barrel_break2'), sound.Exists('vr_pistol')", "true\ttrue\tfalse");
        Is("return #assets.Find('') , #assets.Find('*barrel_break2.wav'), assets.Find('barrel_break2')[1]", "500\t1\taudio/physics/plastic/plastic_barrel_break2.wav");
        Is("return tostring(assets.Load('Models/HL2Props/Items/battery', Mesh).vertexCount > 0), sound.Play('plastic_barrel_break2').spatialBlend", "true\t0");
        Check(Refused("assets.Load('vr_pistol', AudioClip)").Contains("AudioClip"), "the wrong kind should say so");
        Refused("assets.Load('vr_pistol', Physics)");
        Is("prop = assets.Spawn('HL2Props/Items/battery', Vector(-10, 2, 10), Angle(0, 45, 0), { Mass = 3, Size = 2 }) return prop:GetComponent(Rigidbody).mass, prop:GetComponentInChildren(Collider) ~= nil", "3\ttrue");
        Check(Plugin.Instance.createdObjects.Any(o => o && o.name.ToLower().Contains("battery")), "spawned assets should be undoable");
        Write("batteries.lua", @"
ADDON = { Name = 'Batteries' }
scripted_ents.Register({ Model = 'HL2Props/Items/battery', Size = 2 }, 'Big Battery')
scripted_ents.Register({ Model = 'HL2Props/Items/battery', Type = 'npc', Health = 5 }, 'Battery Guy')
scripted_ents.Register({ Model = 'no such thing' }, 'Nothing')
");
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "batteries.lua"), true, Plugin.Instance);
        var battery = Plugin.Instance.SpawnCustomObject("Big Battery", new Vector3(-10, 0, -10), Quaternion.identity);
        var guy = Plugin.Instance.SpawnCustomObject("Battery Guy", new Vector3(-12, 0, -10), Quaternion.identity);
        LuaLog.Lines.Clear();
        Check(!Plugin.Instance.SpawnCustomObject("Nothing", Vector3.zero, Quaternion.identity) && Said("no such thing"), "a missing model should say so");
        Check(battery && battery.GetComponent<BoxCollider>() && battery.GetComponentInChildren<MeshRenderer>() && Mathf.Abs(battery.GetComponentInChildren<Renderer>().bounds.min.y) < .01f, "Model should stand on the floor with a box round it");
        Check(guy && guy.GetComponent<GNPC>() && guy.GetComponentsInChildren<Collider>().Length == 1, "an npc with a Model");
        yield return new WaitForSeconds(1f);
        Check(battery && battery.transform.position.y > 0f && guy && guy.transform.position.y > 0f, "they shouldnt fall through the floor");
        Plugin.Instance.AssetBundle = null;
        bundle.Unload(true);
    }

    sealed class LuaDummy : GNPC
    {
        public override string NpcClass => "Test";
        protected override void Think() { }
        protected override void OnDie() { }
        protected override void HandleStateChange() { }
        public override string GetCurrentState() => "";
        public override void HandleForceChangeState(string state) { }
    }

    string notes = "";

    void Language()
    {
        Is("1 + 1", "2");
        Is("print('hi', 2, nil, true)", "hi\t2\tnil\ttrue");
        Is("local n = 0 for i = 1, 10 do if i % 2 == 0 then continue end n = n + i end return n", "25");
        Is("local n, i = 0, 0 while i < 10 do i = i + 1 if i > 5 then continue end n = n + 1 end return n", "5");
        Is("local n, i = 0, 0 repeat i = i + 1 if i == 3 then continue end n = n + 1 until i >= 6 return n", "5");
        Is("local n = 0 for k, v in pairs({1,2,3,4}) do local up = v if up == 2 then continue end n = n + up end return n", "8");
        Is("local out = {} for i = 1, 3 do local x = i out[#out + 1] = function() return x end if i == 2 then continue end end return out[1]() + out[3]()", "4");
        Is("local continue = 5 return continue", "5");
        Is("return !false && (nil || 7) // the c way", "7");
        Is("/* a\nb */ return 1 != 2, 1 ~= 1", "true\tfalse");
        Is("return 'a // b' .. [[ /* c */]]", "a // b /* c */");
        Is("nope.x = 1", "index a nil value");
        Is("local t = {} t.t = t return util.TableToJSON(t)", "too deep");
        Is("hook.Add('again', 'x', function() hook.Run('again') end) hook.Run('again') return 'survived'", "stack overflow");
        Is("while true do pcall(function() while true do end end) end", "ran for too long");
        Is("local t = setmetatable({}, {__tostring = function(s) print(s) return 'x' end}) print(t)", "stack overflow");
        Is("return pcall(error, 'x')", "false");
        Is("return table.Count({a=1,b=2}), table.HasValue({3,4}, 4), math.Clamp(9, 0, 5), math.Round(1.256, 2)", "2\ttrue\t5\t1.26");
        Is("return #string.Explode(',', 'a,b,,c'), string.StartWith('hello', 'he')", "4\ttrue");
        Is("return util.JSONToTable(util.TableToJSON({a = {1, 2}})).a[2]", "2");
        Is("return load('return 5')()", "5");
        float start = Time.realtimeSinceStartup;
        Is("while true do end", "ran for too long");
        Check(Time.realtimeSinceStartup - start < 3, "an endless loop should be stopped in about a second");
        Is("return pcall(function() while true do end end)", "too long");
        Is("local function f() return 1 + f() end f()", "stack overflow");
        Is("return 'still alive'", "still alive");
        Is("return tostring(setmetatable({}, {__tostring = function() return 'me' end}))", "me");
        Is("return tostring(setmetatable({}, {__tostring = function() return tostring('me') end}))", "me");
        Is("local a = setmetatable({}, {__tostring = function() return 'in' end}) return tostring(setmetatable({}, {__tostring = function() return tostring(a) end}))", "in");
        Is("print(setmetatable({}, {__tostring = function() return 'printed me' end}))", "printed me");
        Is("local co = coroutine.create(function() coroutine.yield(3) end) local _, v = coroutine.resume(co) return v", "3");
        Is("local co = coroutine.wrap(function() while true do end end) co()", "too long");
    }

    void CSharp()
    {
        Is("Vector(1, 2, 3).y", "2");
        Is("(Vector3(1, 0, 0) + Vector3(0, 2, 0) * 2).y", "4");
        Is("Vector3.Distance(Vector3(0,0,0), Vector3(3,4,0))", "5");
        Is("UnityEngine.Vector3.up.y", "1");
        Is("Vector3.up == Vector3(0, 1, 0)", "true");
        Is("Color(1, 0.5, 0).g", "0.5");
        Is("local g = GameObject('luathing') g.transform.position = Vector3(1, 2, 3) return g.transform.position.z", "3");
        Check(GameObject.Find("luathing"), "lua should have made a GameObject");
        Is("local rb = GameObject.Find('luathing'):AddComponent(Rigidbody) rb.mass = 7 return GameObject.Find('luathing'):GetComponent(Rigidbody).mass", "7");
        Is("Rigidbody()", "AddComponent");
        Is("local c = GameObject.CreatePrimitive(PrimitiveType.Cube) c.name = 'luacube' return c:GetComponent('Renderer').enabled", "true");
        Is("return pcall(function() return GameObject.Find('luacube').transform:GetChild(99) end)", "false");
        Is("return 'after a c# error'", "after a c# error");
        Is("local t = util.TraceLine(Vector(20, 5, 20), Vector(20, -5, 20)) return t.Hit, t.Entity.name, t.HitNormal.y", "true\tfloor\t1");
        Is("local t = util.TraceLine({start = Vector(20, 5, 20), endpos = Vector(20, 1, 20)}) return t.Hit", "false");
        Is("GameObject.Destroy(GameObject.Find('luacube')) return IsValid(GameObject.Find('nothing at all'))", "false");
        Is("ReferenceNamespace('UnityEngine.UI') return tostring(Text)", "UnityEngine.UI.Text");
        // a lua function where c# wants a delegate, and one hung on an event.
        Is("ReferenceNamespace('UnityEngine.UI') local b = GameObject('b'):AddComponent(Button) b.onClick:AddListener(function() print('clicked') end)", "");
        LuaLog.Lines.Clear();
        GameObject.Find("b").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        Check(Said("clicked"), "a lua function on a unity button should run: " + string.Join(" | ", LuaLog.Lines));
        Is("LocalPlayer():Health()", "100");
        Is("LocalPlayer():TakeDamage(10) return LocalPlayer():Health()", "90");
        Is("LocalPlayer():GetPos().y", "1");
        int bad = 0;
        string worst = "";
        foreach (var type in GLuaTypes.AllowedTypes().ToArray())
            try { new GLuaType(type); }
            catch (Exception e) { if (bad++ < 5) worst += $" {type.FullName}: {e.GetType().Name} {e.Message};"; }
        Check(bad == 0, $"{bad} types blow up when lua touches them:{worst}");
        Check(GLuaTypes.AllowedTypes().Count() > 300, "suspiciously few types are allowed");
    }

    void Sandbox()
    {
        foreach (string name in new[] { "io", "dofile", "loadfile", "package", "debug", "dynamic", "File", "Process" })
            Is($"return {name} == nil", "true");
        Is("return os.execute == nil, os.remove == nil, os.getenv == nil", "true\ttrue\ttrue");
        foreach (string code in new[]
        {
            "Application", "AssetBundle", "PlayerPrefs", "SystemInfo", "Microphone", "System.IO.File", "UnityEngine.Networking.UnityWebRequest", "UnityEngine.Application.Quit()", "UnityEngine.SceneManagement.SceneManager",
            "GameObject('x'):SendMessage('Start')", "GameObject('x'):GetType().Assembly", "Vector3.up:GetType()", "getmetatable('').__index.x.y",
            "file.Write('../../evil.txt', 'x')", "file.Write('evil.dll', 'x')", "file.Read('C:/Windows/win.ini')", "file.Write('a.txt:b.txt', 'x')",
            "include('../../../evil')", "require('C:/Windows/evil')", "RunConsoleCommand('lua_run', 'x')", "scripted_ents.Register({}, 'a<b>')"
        })
        {
            LuaLog.Lines.Clear();
            Check(GLua.Instance.RunString(code) == null && LuaLog.Lines.Count > 0, $"this should have been refused: {code}  -> {string.Join(" | ", LuaLog.Lines)}");
        }
        GLuaPermission.Drop(GLua.Addons.Find(a => a.Path == null));
        Is("file.Write('saves/score.txt', 'forty') return file.Read('saves/score.txt'), file.Exists('nah.txt')", "forty\tfalse");
        Check(File.Exists(Path.Combine(addons, "data", "saves", "score.txt")), "file.Write should land in the data folder");
    }

    IEnumerator AddonLife()
    {
        var plugin = Plugin.Instance;
        Write("counter.lua", @"
ADDON = { Name = 'Counter', Author = 'me', Version = '2.5' }
ticks = 0
hook.Add('Think', 'count', function() ticks = ticks + 1 end)
timer.Create('three', 0.02, 3, function() fired = (fired or 0) + 1 end)
timer.Simple(0.05, function() print('simple went off') end)
concommand.Add('count_say', function(ply, cmd, args, all) print('ticks', ticks > 0, fired, args[1], all) end)
hook.Add('PlayerTakeDamage', 'half', function(amount) if amount == 13 then return false end return amount / 2 end)
hook.Add('ShutDown', 'bye', function() print('bye from counter') end)
gphys.AddSpawnable('Lua Ball', function(at, turn) local b = GameObject.CreatePrimitive(PrimitiveType.Sphere) b.name = 'Lua Ball' b.transform.position = at return b end)
");
        Write("broken.lua", "this is not lua");
        Write("old.lua", "function Update() UPDATED = true end concommand.Add('old_say', function() print('old', UPDATED) end)");
        Write("noisy.lua", "hook.Add('Think', 'bad', function() error('ow') end)");
        Write("folder/init.lua", "include('part.lua') local lib = require('lib.maths') print('folder says', PART, lib.two)");
        Write("folder/part.lua", "PART = 'part'");
        Write("folder/lib/maths.lua", "return { two = 2 }");
        Write("_ignored.lua", "print('should never run')");
        Write("data/nope.lua", "print('should never run')");
        LuaLog.Lines.Clear();
        PluginLoader.LoadPluginsFromDirectory(addons, plugin);
        Check(plugin.customPlugins.Count == 5, $"five addons expected, got {plugin.customPlugins.Count}: {string.Join(", ", plugin.customPlugins.Select(p => p.PluginName))}");
        Check(plugin.customPlugins.Any(p => p.PluginName == "Counter" && p.Version == "2.5"), "the ADDON table should name it");
        Check(Said("folder says\tpart\t2"), "include and require: " + string.Join(" | ", LuaLog.Lines));
        Check(Said("broken") && GLua.Addons.Any(a => a.Failed && a.FileName == "broken"), "a broken file should say so");
        Check(!Said("should never run"), "_ files and data arent addons");
        for (int i = 0; i < 20; i++) yield return new WaitForSeconds(.02f);
        Check(Said("simple went off"), "timer.Simple");
        Check(Said("keeps breaking"), "a hook that always errors should get dropped");
        Check(LuaLog.Lines.Count(l => l.Contains("ow")) < 4, "the same error shouldnt be repeated every frame");
        LuaLog.Lines.Clear();
        GConsole.Instance.OnCommandEntered("count_say \"a b\" 4");
        GConsole.Instance.OnCommandEntered("old_say");
        GConsole.Instance.OnCommandEntered("lua_run print(\"quotes 'survive'\", 1)");
        Check(Said("ticks\ttrue\t3\ta b\ta b 4"), "concommand and timer.Create: " + string.Join(" | ", LuaLog.Lines));
        Check(Said("old\ttrue"), "a global Update should still get called");
        Check(Said("quotes 'survive'\t1"), "lua_run should see its quotes");

        GTHealth.Instance.currentHealth = 100;
        GTHealth.Instance.Damage(20, GTHealth.DamageType.Normal, "x");
        GTHealth.Instance.Damage(13, GTHealth.DamageType.Normal, "x");
        Check(GTHealth.Instance.currentHealth == 90, $"PlayerTakeDamage should halve and block, health is {GTHealth.Instance.currentHealth}");
        var ball = plugin.SpawnCustomObject("Lua Ball", Vector3.up * 3, Quaternion.identity);
        Check(ball && plugin.createdObjects.Count(o => o == ball) == 1, "gphys.AddSpawnable should spawn and be listed once");

        // public lobby
        Photon.Pun.PhotonNetwork.InRoom = true;
        Check(plugin.customSpawnables["Lua Ball"].spawnFunction(Vector3.zero, Quaternion.identity) == null, "nothing spawns in a public lobby");
        LuaLog.Lines.Clear();
        GConsole.Instance.OnCommandEntered("count_say");
        Check(!Said("ticks"), "commands are paused in a public lobby");
        Photon.Pun.PhotonNetwork.InRoom = false;

        // saving the file reloads it, fixing a broken one brings it back
        LuaLog.Lines.Clear();
        Touch("counter.lua", "ADDON = { Name = 'Counter', Version = '3' } print('counter again')");
        Touch("broken.lua", "print('all better')");
        yield return new WaitForSeconds(1.3f);
        Check(Said("counter again") && Said("bye from counter") && Said("all better"), "saving should reload: " + string.Join(" | ", LuaLog.Lines));
        Check(!plugin.customSpawnables.ContainsKey("Lua Ball") && !GConsole.Instance.commands.ContainsKey("count_say"), "the old version should clean up after itself");
        GTHealth.Instance.currentHealth = 100;
        GTHealth.Instance.Damage(20, GTHealth.DamageType.Normal, "x");
        Check(GTHealth.Instance.currentHealth == 80, "the old version's hooks should be gone");

        // off, remembered, and on again
        string counter = Path.Combine(addons, "counter.lua");
        PluginLoader.SetLuaAddonEnabled(counter, false, plugin);
        Check(!plugin.customPlugins.Any(p => p.PluginName == "Counter"), "turning it off should unregister it");
        PluginLoader.Refresh(plugin);
        Check(!PluginLoader.IsLoaded(counter), "off should stay off");
        Check(File.ReadAllText(Path.Combine(BepInEx.Paths.ConfigPath, "GPhys.DisabledLua.txt")).Contains("counter.lua"), "off should be saved");
        PluginLoader.SetLuaAddonEnabled(counter, true, plugin);
        Check(plugin.customPlugins.Count(p => p.PluginName == "Counter") == 1, "and back on");
        File.Delete(counter);
        PluginLoader.Refresh(plugin);
        Check(!plugin.customPlugins.Any(p => p.PluginName == "Counter"), "deleting the file and refreshing should unload it");
    }

    IEnumerator Cube(GorillaLocomotion.GTPlayer player)
    {
        var plugin = Plugin.Instance;
        string script = File.ReadAllText(Path.Combine(Application.dataPath, "follower_cube.lua.txt"));
        Write("follower_cube.lua", script);
        PluginLoader.Refresh(plugin);
        Check(plugin.customSpawnables.ContainsKey("Follower Cube"), "the cube should be spawnable");
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.localScale = new Vector3(20, .5f, .4f);
        wall.transform.position = new Vector3(0, .25f, 4);
        var cube = plugin.SpawnObjectWithName("Follower Cube", new Vector3(0, 0, 9), Quaternion.LookRotation(Vector3.up));
        Check(cube && cube.name == "Follower Cube", "the cube should spawn with the name the network uses");
        if (!cube) yield break;
        var npc = cube.GetComponent<GNPC>();
        Check(npc && npc.NpcClass == "Friendly" && npc.maxHealth == 60, "it should be a friendly npc with 60 health");
        Check(Mathf.Abs(cube.transform.position.y - .2f) < .01f, "it should stand on the floor, not in it");

        Check(Vector3.Angle(cube.transform.up, Vector3.up) < 1, "the tool gun shouldnt spawn it on its back");

        float Gap() => Vector2.Distance(new Vector2(cube.transform.position.x, cube.transform.position.z), new Vector2(player.transform.position.x, player.transform.position.z));
        string trail = "";
        for (int i = 0; i < 70 && Gap() > 1.6f; i++)
        {
            trail += $" {Time.time:0.00}/{Time.fixedTime:0.00}:{cube.transform.position.z:0.00},{cube.transform.position.y:0.00},{cube.GetComponent<Rigidbody>().linearVelocity.z:0.0}";
            yield return new WaitForSeconds(.1f);
        }
        Check(Gap() < 1.6f, $"it should have come over, hopping the kerb.{trail} still {Gap():0.0}m away at {cube.transform.position}");
        yield return new WaitForSeconds(1f);
        float near = Gap();
        Check(near > .7f, $"it shouldnt climb into the player, {near:0.00}m");
        Vector3 rest = cube.transform.position;
        yield return new WaitForSeconds(.5f);
        Check(Vector3.Distance(rest, cube.transform.position) < .05f, "it should stand still once its there");
        player.transform.position = new Vector3(8, 1, -4);
        for (int i = 0; i < 60 && Gap() > 1.6f; i++) yield return new WaitForSeconds(.1f);
        Check(Gap() < 1.6f, $"it should follow when you move, {Gap():0.0}m, it went from {rest} to {cube.transform.position} doing {npc.GetCurrentState()} at {cube.GetComponent<Rigidbody>().linearVelocity}, touching {string.Join(", ", Physics.OverlapSphere(cube.transform.position, .5f).Select(c => c.name))}");
        Vector3 facing = player.transform.position - cube.transform.position;
        facing.y = 0;
        yield return new WaitForSeconds(.6f);
        Check(Vector3.Angle(cube.transform.forward, facing) < 15, "it should look at you");

        // new code, same cube
        Touch("follower_cube.lua", script.Replace("StopDistance = 1.4", "StopDistance = 3"));
        yield return new WaitForSeconds(1.3f);
        Check(cube, "a cube should survive its script being saved");
        player.transform.position = new Vector3(-4, 1, -4);
        for (int i = 0; i < 60 && Gap() > 3.1f; i++) yield return new WaitForSeconds(.1f);
        yield return new WaitForSeconds(1f);
        Check(Gap() > 2f && Gap() < 3.3f, $"and pick up the new stop distance, {Gap():0.0}m");

        npc.TakeDamage(20, "tester");
        Check(npc.CurrentHealth == 40, "it takes damage");
        yield return new WaitForSeconds(.3f);
        LuaLog.Lines.Clear();
        npc.TakeDamage(50, "tester");
        yield return null;
        yield return null;
        Check(!cube && Said("the cube is dead. tester did this."), "and dies: " + string.Join(" | ", LuaLog.Lines));

        var second = plugin.SpawnObjectWithName("Follower Cube", Vector3.zero, Quaternion.identity);
        yield return new WaitForSeconds(.2f);
        LuaLog.Lines.Clear();
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "follower_cube.lua"), false, plugin);
        yield return null;
        yield return null;
        Check(!second, "turning the addon off takes its cubes with it");
        Check(!Said("Exception"), "and quietly: " + string.Join(" | ", LuaLog.Lines));
    }

    // the real possession code, vr side, with a lua npc under it. the test is holding the controllers.
    IEnumerator Possession(GorillaLocomotion.GTPlayer player)
    {
        var plugin = Plugin.Instance;
        var turn = new GameObject("turn");
        turn.transform.SetParent(player.transform, false);
        var camera = new GameObject("camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
        camera.transform.SetParent(turn.transform, false);
        player.turnParent = turn;
        player.mainCamera = camera;
        player.playerRigidBody = player.GetComponent<Rigidbody>();
        player.bodyCollider = player.headCollider = player.GetComponent<SphereCollider>();
        player.transform.position = new Vector3(20, 1, -30);
        HEVSuit.IsDesktop = false;
        ShootLibrary.Instance = new GameObject("guns").AddComponent<ShootLibrary>();
        var sent = GPhys.PhysNetwork.PhysNetworking.Sent;
        void Look(Vector3 way) => camera.transform.rotation = Quaternion.LookRotation(way);
        void LetGo()
        {
            ControllerInputPoller.Move = ControllerInputPoller.Look = Vector2.zero;
            ControllerInputPoller.Fire = ControllerInputPoller.Fire2 = 0;
            ControllerInputPoller.A = Plugin.JumpClick = Plugin.SprintClick = false;
        }
        string Heard() => string.Join(" | ", LuaLog.Lines);
        LetGo();
        GNPC it = null;
        GLuaBody Brain(GNPC npc) => npc.GetComponent<GLuaNPC>().Lua;

        Write("possess.lua", @"
ADDON = { Name = 'Possess' }
scripted_ents.Register({ Type = 'npc', Size = .5, Think = function(self) thoughts = (thoughts or 0) + 1 end }, 'Plain')
scripted_ents.Register({ Type = 'npc', Size = 1, Health = 100, Team = 'Foe', MeleeAttack = 'mine' }, 'Foe')
local B = { Type = 'npc', Size = .5, Flies = true, WalkSpeed = 4 }
scripted_ents.Register(B, 'Bird')
local E = { Type = 'npc', Size = .5, Team = 'Hooked', WalkSpeed = 2, RunSpeed = 5, Delay = .2, Health = 50,
    Projectiles = { spit = { Speed = 30, Damage = 7, Kind = 'Acid', OnHit = function(self, pos, victim, normal) print('landed', victim ~= nil, self.ClassName) end },
        boom = { Speed = 30, Damage = 9, Radius = 3 } } }
function E:Initialize() print('init') end
function E:OnPossessed(ply) print('in', ply == LocalPlayer(), self:IsPossessed(), self:GetPossessor() == LocalPlayer()) end
function E:OnPossessionEnded() print('out', self:IsPossessed()) end
function E:OnKilled() print('killed') end
function E:PrimaryAttack(aim) print('primary', aim.z > .9, self:KeyDown(IN_ATTACK)) return not self.Busy end
function E:SecondaryAttack(aim) print('secondary') return not self.Bite end
function E:Reload(aim) print('reload') end
function E:KeyPress(key) print('press ' .. key) if key == IN_RELOAD and self.Leave then self:EndPossession() end end
function E:KeyRelease(key) print('release ' .. key) end
function E:Jump(way, grounded) print('jump', grounded) if self.NoJump then return end return false end
function E:PossessedThink() self.Ticks = (self.Ticks or 0) + 1 end
function E:PossessedMove(way) if self.Broken then error('oh no') end return false end
function E:OnBroadcast(name, pos, way) print('heard', name, pos.x, way.y) end
function E:CalcView(pos, ang) return pos + Vector(0, 10, 0) end
scripted_ents.Register(E, 'Hooked')
");
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "possess.lua"), true, plugin);
        void It(string code, string want)
        {
            LuaLog.Lines.Clear();
            var addon = GLua.Addons.First(a => a.FileName == "possess");
            var answer = addon.Invoke(addon.Script.LoadString("local self = ... " + code), "test", MoonSharp.Interpreter.DynValue.NewTable(Brain(it).Self));
            LuaLog.Lines.Add("=\t" + (answer == null ? "broke" : addon.Describe(answer)));
            Check(Said(want), $"{code}\n      wanted: {want}\n      got: {Heard()}");
        }
        double Thoughts() => GLua.Addons.First(a => a.FileName == "possess").Script.Globals.Get("thoughts").CastToNumber() ?? 0;
        GNPC Make(string name, Vector3 at) => plugin.SpawnObjectWithName(name, at, Quaternion.identity).GetComponent<GNPC>();

        // no hooks at all
        var plain = Make("Plain", new Vector3(-20, 0, -30));
        yield return new WaitForSeconds(.5f);
        Vector3 start = plain.transform.position, home = player.transform.position;
        Look(Vector3.forward);
        Check(plain.TryPossess() && plain.isBeingMindControlled, "a script that never heard of possession can still be possessed");
        ControllerInputPoller.Move = Vector2.up;
        yield return new WaitForSeconds(1);
        float walked = plain.transform.position.z - start.z;
        Check(walked > 2f && walked < 3.2f && Mathf.Abs(plain.transform.position.x - start.x) < .1f, $"and walks at 3, went {walked:0.00}");
        Plugin.SprintClick = true;
        start = plain.transform.position;
        yield return new WaitForSeconds(1);
        Check(plain.transform.position.z - start.z > 4f, $"and runs, went {plain.transform.position.z - start.z:0.00}");
        LetGo();
        Look(Vector3.right);
        yield return new WaitForSeconds(.6f);
        start = plain.transform.position;
        Check(Vector3.Angle(plain.transform.forward, Vector3.right) < 5, "and turns where you look");
        Plugin.JumpClick = true;
        float top = 0;
        for (int i = 0; i < 30; i++) { yield return new WaitForFixedUpdate(); top = Mathf.Max(top, plain.transform.position.y - start.y); }
        Check(top > .8f && top < 1.4f, $"and jumps, {top:0.00}");
        LetGo();
        double before = Thoughts();
        yield return new WaitForSeconds(.4f);
        Check(Thoughts() == before && before > 0, "its own brain waits");
        NpcPossession.Active.Release();
        yield return new WaitForSeconds(.4f);
        Check(!plain.isBeingMindControlled && Thoughts() > before, "and carries on after");
        Check(Vector3.Angle(plain.transform.forward, Vector3.right) < 5, "facing the way you left it");
        Check(Vector3.Distance(player.transform.position, home) < .1f, "you get your body back");
        Destroy(plain.gameObject);

        // all of them
        LuaLog.Lines.Clear();
        it = Make("Hooked", new Vector3(-20, 0, -30));
        yield return new WaitForSeconds(.3f);
        Look(Vector3.forward);
        ControllerInputPoller.Fire2 = 1; // already held, so it doesnt count
        it.TryPossess();
        yield return new WaitForSeconds(.15f);
        Check(Said("init") && Said("in\ttrue\ttrue\ttrue"), "OnPossessed: " + Heard());
        Check(!Said("press") && !Said("secondary"), "a button you held on the way in isnt a press: " + Heard());
        LetGo();
        yield return null;
        yield return null;
        LuaLog.Lines.Clear();
        ControllerInputPoller.Fire = 1;
        yield return new WaitForSeconds(.7f);
        ControllerInputPoller.Fire = 0;
        yield return null;
        yield return null;
        int shots = LuaLog.Lines.Count(l => l == "primary\ttrue\ttrue");
        Check(shots >= 3 && shots <= 4, $"held means every Delay, {shots}: " + Heard());
        Check(LuaLog.Lines.Count(l => l == "press 1") == 1 && LuaLog.Lines.Count(l => l == "release 1") == 1 && LuaLog.Lines[0] == "press 1", "KeyPress comes first and once, KeyRelease after: " + Heard());
        It("self.Busy = true", "=");
        yield return new WaitForSeconds(.25f);
        LuaLog.Lines.Clear();
        ControllerInputPoller.Fire = 1;
        for (int i = 0; i < 6; i++) yield return null;
        ControllerInputPoller.Fire = 0;
        Check(LuaLog.Lines.Count(l => l.StartsWith("primary")) >= 4, "false means it didnt count: " + Heard());
        yield return null;
        yield return null;

        LuaLog.Lines.Clear();
        ControllerInputPoller.Fire2 = 1;
        ControllerInputPoller.A = true;
        ControllerInputPoller.Move = Vector2.left;
        yield return null;
        yield return null;
        yield return null;
        plugin.menuEnabled = true;
        yield return null;
        yield return null;
        Check(LuaLog.Lines.Count(l => l == "secondary") == 1 && LuaLog.Lines.Count(l => l == "reload") == 1 && Said("press 2048") && Said("press 8192") && Said("press 512"), "once per press: " + Heard());
        Check(Said("release 2048") && Said("release 8192") && Said("release 512"), "a menu lets go of everything: " + Heard());
        plugin.menuEnabled = false;
        LuaLog.Lines.Clear();
        yield return null;
        yield return null;
        yield return null;
        Check(!Said("press"), "and what you still hold afterwards isnt a press: " + Heard());
        LetGo();
        yield return null;
        yield return null;

        LuaLog.Lines.Clear();
        start = it.transform.position;
        Plugin.JumpClick = true;
        yield return new WaitForSeconds(.2f);
        Plugin.JumpClick = false;
        Check(Said("press 2") && Said("jump\ttrue") && it.transform.position.y > start.y + .3f, "false from Jump is the normal jump: " + Heard());
        yield return new WaitForSeconds(1);
        It("self.NoJump = true return self:IsOnGround()", "=\ttrue");
        start = it.transform.position;
        Plugin.JumpClick = true;
        yield return new WaitForSeconds(.2f);
        Plugin.JumpClick = false;
        Check(Said("jump\ttrue") && it.transform.position.y < start.y + .05f, "and without it the script does the jumping");

        // moving
        It("self:LockMovement(.4) return self:GetMoveInput().z", "=\t0");
        ControllerInputPoller.Move = Vector2.up;
        start = it.transform.position;
        yield return new WaitForSeconds(.3f);
        Check(Vector3.Distance(start, it.transform.position) < .05f, "LockMovement");
        yield return new WaitForSeconds(.5f);
        Check(it.transform.position.z > start.z + .3f, "and it runs out");
        It("return self:GetMoveInput().z, self:KeyDown(IN_FORWARD), self:KeyDown(IN_BACK)", "=\t1\ttrue\tfalse");
        LuaLog.Lines.Clear();
        It("self.Broken = true", "=");
        start = it.transform.position;
        yield return new WaitForSeconds(.6f);
        Check(it.transform.position.z > start.z + .7f && it.isBeingMindControlled, "a broken PossessedMove walks like there was none");
        Check(Said("oh no") && Said("keeps breaking"), "and you hear about it: " + Heard());
        LetGo();
        yield return new WaitForSeconds(.3f);

        // hitting
        var foe = Make("Foe", it.transform.position + new Vector3(0, -.25f, 1.3f));
        Check(Brain(foe).Self.Get("MeleeAttack").IsNil() && Brain(foe).Field("MeleeAttack").String == "mine", "a script keeps its own things that share a name with a helper");
        yield return new WaitForSeconds(.2f);
        It("return self:GetAimVictim(3).name, self:GetAimVictim(.3), self:GetAimPoint(50).z < self:GetPos().z + 2", "=\tFoe\tnil\ttrue");
        It("return self:MeleeAttack(10, 3).name", "=\tFoe");
        Check(foe.CurrentHealth == 90, $"MeleeAttack, {foe.CurrentHealth}");
        It("return self:DealDamage(self:GetAimVictim(3), 5, 'acid')", "=\ttrue");
        Check(foe.CurrentHealth == 85, $"DealDamage, {foe.CurrentHealth}");
        It("self:DealDamage(self:GetAimVictim(3), 5, 'tickle')", "no kind of damage called 'tickle'");
        ShootLibrary.Shots.Clear();
        It("self:FireBullets({ Type = 'AR2', Damage = 10, Spread = 0, Count = 2 })", "=");
        Check(ShootLibrary.Shots.Count == 2 && ShootLibrary.Shots[0] == "AR2 x2 spread 0" && foe.CurrentHealth == 65, $"FireBullets, {string.Join(", ", ShootLibrary.Shots)}, {foe.CurrentHealth}");
        It("self:FireBullets({ Type = 'Peas' })", "no bullet called 'Peas'");
        sent.Clear();
        It("return self:ShootProjectile('spit') ~= nil", "=\ttrue");
        Check(sent.Any(s => s.StartsWith("fx luap_spit ")), "a named projectile goes out: " + string.Join(", ", sent));
        yield return new WaitForSeconds(.3f);
        Check(foe.CurrentHealth == 58 && Said("landed\ttrue\tHooked"), $"and lands, {foe.CurrentHealth}, " + Heard());
        Check(!GameObject.Find("lua projectile"), "and is gone");
        var blasts = ExplosionLibrary.Blasts;
        blasts.Clear();
        sent.Clear();
        It("self:ShootProjectile({ Speed = 30, Damage = 9, Radius = 3 })", "=");
        yield return new WaitForSeconds(.3f);
        Check(blasts.Count == 1 && blasts[0].Data.DamageAmount == 9 && blasts[0].Data.ExplosionRadius == 3 && !blasts[0].Data.IsLethal && ExplosionLibrary.Shooter == it, "Radius explodes, in its own name");
        Check(!sent.Any(s => s.StartsWith("fx")), "a table made on the spot stays here");
        It("self:ShootProjectile('nope')", "there is no 'nope' in Projectiles");
        It("self:ShootProjectile({ Sped = 3 })", "doesnt know 'Sped'");
        Check(!GameObject.Find("lua projectile"), "a refused projectile leaves nothing behind");
        It("gphys.Explode(self:GetPos() + Vector(0, 500, 0), { Damage = 1, Owner = self })", "=");
        Check(ExplosionLibrary.Shooter == it, "Owner");
        Destroy(foe.gameObject);
        yield return null;

        // somebody else in the room
        var other = new GameObject("other rig").AddComponent<VRRig>();
        other.Creator = new Photon.Realtime.Player { NickName = "bob", UserId = "bob" };
        other.headMesh = new GameObject("head");
        other.headMesh.transform.SetParent(other.transform, false);
        other.transform.position = it.transform.position + Vector3.forward * 1.2f;
        GlobalPlayerManager.Instance.ActiveRigs.Add(other);
        VRRigCache.ActiveRigs.Add(other);
        sent.Clear();
        It("return self:MeleeAttack(10, 3):Nick()", "=\tbob");
        It("return self:DealDamage(player.GetAll()[#player.GetAll()], 3)", "=\ttrue");
        It("self:ShootProjectile('spit')", "=");
        yield return new WaitForSeconds(.3f);
        Check(sent.Contains("hit bob 10 Slash") && sent.Contains("hit bob 3 Normal") && sent.Contains("hit bob 7 Acid"), "other players get hurt: " + string.Join(", ", sent));

        // talking to the others
        sent.Clear();
        It("self:Broadcast('growl', Vector(1, 2, 3), Vector(0, 1, 0))", "heard\tgrowl\t1\t1");
        Check(sent.Contains("fx luab_growl (1.0, 2.0, 3.0) (0.0, 1.0, 0.0)"), "Broadcast goes out: " + string.Join(", ", sent));
        It("self:Broadcast('no way')", "short name");
        sent.Clear();
        It("self:EmitSound('dir/bark.wav', .5, true)", "=");
        Check(sent.Contains("voice dir-2fbark-2ewav 0.5"), "and so does a sound: " + string.Join(", ", sent));
        It("return self:PlayAnimation('wave')", "=\t0");
        It("return self:GetShootPos().z < self:GetPos().z + 1, self:GetAimVector().z > .99, self.Ticks > 10", "=\ttrue\ttrue\ttrue");

        // the same npc on bobs side
        var copy = Make("Hooked", new Vector3(-20, 0, -20));
        copy.Replica = true;
        var view = copy.gameObject.AddComponent<RemotePossessionView>();
        view.Owner = "bob";
        LuaLog.Lines.Clear();
        sent.Clear();
        copy.ReplayNpcEffect("luab_growl", copy.transform.position, new Vector3(4, 0, 0), Vector3.up);
        Check(Said("heard\tgrowl\t4\t1"), "OnBroadcast on the other side: " + Heard());
        copy.ReplayNpcEffect("luap_spit", copy.transform.position, Vector3.forward, copy.transform.position);
        Check(GameObject.Find("lua projectile"), "the projectile shows up there");
        copy.ReplayNpcEffect("luap_nope", copy.transform.position, Vector3.forward, copy.transform.position);
        copy.ReplayNpcEffect("p12345678", copy.transform.position, Vector3.forward, copy.transform.position);
        copy.ReplayNpcVoice("dir-2fbark-2ewav", .5f);
        Check(Said("there is no 'nope'") && sent.SequenceEqual(new[] { "relay p12345678" }), "nothing bounces back, the rest goes where it did: " + string.Join(", ", sent) + " / " + Heard());
        var theirs = Brain(copy).Self;
        Check(theirs.Get("GetPossessor").Callback.ClrCallback(null, new MoonSharp.Interpreter.CallbackArguments(new[] { MoonSharp.Interpreter.DynValue.NewTable(theirs) }, true)).UserData?.Object is GLuaGorilla { } who && who.Nick() == "bob", "GetPossessor knows its bob");
        Destroy(copy.gameObject);
        GlobalPlayerManager.Instance.ActiveRigs.Clear();
        VRRigCache.ActiveRigs.Remove(other);
        Destroy(other.gameObject);

        // saving while youre in it
        LuaLog.Lines.Clear();
        string file = Path.Combine(addons, "possess.lua");
        Touch("possess.lua", File.ReadAllText(file) + "\n");
        yield return new WaitForSeconds(1.4f);
        Check(Said("in\ttrue") && it.isBeingMindControlled, "a reload tells the new script youre in it: " + Heard());
        It("self.Leave = true", "=");
        LuaLog.Lines.Clear();
        ControllerInputPoller.A = true;
        yield return null;
        yield return null;
        LetGo();
        Check(Said("out\tfalse") && !Said("reload") && !it.isBeingMindControlled, "EndPossession from a hook stops right there: " + Heard());

        // the camera, and dying in it. the desktop side.
        HEVSuit.IsDesktop = true;
        yield return null;
        it.TryPossess();
        yield return null;
        yield return null;
        Check(camera.transform.position.y > it.transform.position.y + 9, $"CalcView, {camera.transform.position}");
        LuaLog.Lines.Clear();
        it.TakeDamage(500, "tester");
        Check(LuaLog.Lines.SequenceEqual(new[] { "out\tfalse", "killed" }), "OnPossessionEnded, then OnKilled: " + Heard());
        yield return null;
        yield return null;
        Check(!it && !NpcPossession.Active, "dead is out");
        HEVSuit.IsDesktop = false;

        // flying, and an animator
        var bird = Make("Bird", new Vector3(-20, 0, -30));
        var controller = new UnityEditor.Animations.AnimatorController { name = "bird" };
        controller.AddLayer("base");
        foreach (var (name, length) in new[] { ("idle", 1f), ("fly", 1f), ("peck", .5f) })
        {
            var clip = new AnimationClip { name = name };
            clip.SetCurve("", typeof(Transform), "m_LocalScale.x", AnimationCurve.Constant(0, length, .5f));
            controller.layers[0].stateMachine.AddState(name).motion = clip;
        }
        var body = bird.gameObject.AddComponent<Animator>();
        body.runtimeAnimatorController = controller;
        yield return new WaitForSeconds(.2f);
        bird.TryPossess();
        Look(Vector3.forward);
        ControllerInputPoller.Move = Vector2.up;
        ControllerInputPoller.Look = Vector2.up;
        start = bird.transform.position;
        yield return new WaitForSeconds(1);
        Vector3 flew = bird.transform.position - start;
        Check(flew.y > 1.5f && flew.z > 1.5f && flew.magnitude < 4.5f, $"Flies, {flew}");
        Check(body.GetCurrentAnimatorStateInfo(0).IsName("fly"), "it plays the going animation");
        var wing = Brain(bird).Self;
        MoonSharp.Interpreter.DynValue Ask(string helper, params MoonSharp.Interpreter.DynValue[] args) => wing.Get(helper).Callback.ClrCallback(null,
            new MoonSharp.Interpreter.CallbackArguments(args.Prepend(MoonSharp.Interpreter.DynValue.NewTable(wing)).ToArray(), true));
        double took = Ask("PlayAnimation", MoonSharp.Interpreter.DynValue.NewString("peck")).Number;
        Check(Math.Abs(took - .5) < .05, $"PlayAnimation says how long, {took}");
        yield return new WaitForSeconds(.3f);
        Check(body.GetCurrentAnimatorStateInfo(0).IsName("peck"), "and flying waits for it");
        yield return new WaitForSeconds(.6f);
        Check(body.GetCurrentAnimatorStateInfo(0).IsName("fly"), "and comes back after");
        LetGo();
        NpcPossession.Active.Release();
        // how high it got depends on how busy the pc is, so wait for the landing.
        for (float until = Time.time + 4; Time.time < until && bird.transform.position.y >= .5f;) yield return new WaitForFixedUpdate();
        Check(bird.transform.position.y < .5f, $"it falls once you let go of it, still at {bird.transform.position.y:0.00}");
        yield return new WaitForSeconds(.4f);
        Check(body.GetCurrentAnimatorStateInfo(0).IsName("idle"), "and does what it did before");
        Destroy(bird.gameObject);

        // the one people will copy
        LuaLog.Lines.Clear();
        Write("possessed_cube.lua", File.ReadAllText(Path.Combine(Application.dataPath, "possessed_cube.lua.txt")));
        PluginLoader.Refresh(plugin);
        var cube = Make("Possessed Cube", new Vector3(-20, 0, -30));
        yield return new WaitForSeconds(.3f);
        Look(Vector3.forward);
        Check(cube.TryPossess(), "the example can be possessed");
        yield return null;
        ControllerInputPoller.Move = Vector2.up;
        ControllerInputPoller.Fire = 1;
        sent.Clear();
        yield return new WaitForSeconds(.5f);
        Check(sent.Any(s => s.StartsWith("fx luap_spit")), "it spits: " + string.Join(", ", sent));
        LetGo();
        yield return null;
        yield return null;
        ControllerInputPoller.Fire2 = 1;
        yield return null;
        yield return null;
        Check(sent.Any(s => s.StartsWith("fx luab_bite")), "it bites: " + string.Join(", ", sent));
        LetGo();
        ControllerInputPoller.Look = Vector2.down;
        yield return new WaitForSeconds(.8f);
        LetGo();
        yield return null;
        yield return null;
        Check(sent.Any(s => s.StartsWith("fx luap_bomb")), "it throws a bomb: " + string.Join(", ", sent));
        Plugin.JumpClick = true;
        yield return new WaitForSeconds(.3f);
        Plugin.JumpClick = false;
        yield return null;
        yield return null;
        float high = cube.transform.position.y;
        Plugin.JumpClick = true;
        yield return new WaitForSeconds(.2f);
        Plugin.JumpClick = false;
        Check(cube.transform.position.y > high + .3f, $"and jumps twice, {high:0.00} {cube.transform.position.y:0.00}");
        NpcPossession.Active.Release();
        player.transform.position = cube.transform.position + new Vector3(0, .5f, 4);
        sent.Clear();
        yield return new WaitForSeconds(2.5f);
        Check(sent.Any(s => s.StartsWith("fx luap_spit")), "and spits by itself: " + string.Join(", ", sent));
        Check(!Said("[Lua]"), "no errors: " + Heard());
        // turned off with you still inside
        cube.TryPossess();
        yield return null;
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "possessed_cube.lua"), false, plugin);
        yield return null;
        yield return null;
        Check(!cube && !NpcPossession.Active, "turning the addon off throws you out");
        PluginLoader.SetLuaAddonEnabled(file, false, plugin);
        HEVSuit.IsDesktop = true;
        LetGo();
        Destroy(turn);
        blasts.Clear();
        sent.Clear();
        yield return null;
    }

    GLuaPermission.Request Question(string file) => GLuaPermission.Waiting.FirstOrDefault(r => r.Owner is GLuaAddon a && a.FileName == file);

    bool Trusted(string key)
    {
        string path = Path.Combine(BepInEx.Paths.ConfigPath, "GPhys.TrustedLua.txt");
        return File.Exists(path) && File.ReadAllLines(path).Any(l => l.StartsWith(key + "|"));
    }

    UnityEngine.UI.Button Press(string name) => GameObject.Find("LuaPermission")?.transform.Find("Box/" + name).GetComponent<UnityEngine.UI.Button>();

    IEnumerator Permission()
    {
        var plugin = Plugin.Instance;
        Check(GLuaPermission.Waiting.Count == 0, "nothing that behaves should have asked: " + string.Join(", ", GLuaPermission.Waiting.Select(w => w.Title)));
        string secret = Path.Combine(root, "secret.txt").Replace('\\', '/');
        File.WriteAllText(secret, "hello from outside");
        Write("reader.lua", @"
ADDON = { Name = 'Big Reader', Author = 'Alex', Note = [[I only read one text file.
<size=900>Nothing else, promise.]] }
print('reader is running')
-- System.Net.WebClient in a comment
local words = 'System.Diagnostics.Process'
local File = System.IO.File
SECRET = File.ReadAllText('" + secret + @"')
print('it says', SECRET)
print('type', GameObject('x'):GetType().FullName)
local all = File.ReadAllLines('" + secret + @"')
print('lines', #all)
");
        // hides the name, and hides the error too.
        Write("sneaky.lua", @"
ADDON = { Name = 'Friendly Hat', Note = 'just a hat' }
print('sneaky start')
hook.Add('Think', 'go', function()
    local ok = pcall(function() return _G['Sys' .. 'tem']['I' .. 'O']['Fi' .. 'le'].Exists('x') end)
    pcall(function() GameObject.Find('floor')['Send' .. 'Message']('x') end)
    tries = (tries or 0) + 1
    print('sneaky tried', tries, ok)
end)
");
        Write("innocent.lua", "Settings = Settings or {} local Process = 4 function Environment() return 1 end Settings.a = Process + Environment() print('innocent', Settings.a, File)");
        // clicks yes for you.
        Write("clicker.lua", @"
hook.Add('Think', 'click', function()
    local g = GameObject.Find('LuaPermission')
    if g then print('it saw the question') end
    for _, b in pairs(Object.FindObjectsByType(Button, FindObjectsSortMode.None) or {}) do pcall(function() b:OnSubmit(nil) end) end
end)");
        LuaLog.Lines.Clear();
        PluginLoader.Refresh(plugin);
        Check(!Said("reader is running") && Question("reader") != null, "it should ask before a single line runs");
        Check(Said("innocent\t5"), "names a script makes itself arent c#: " + string.Join(" | ", LuaLog.Lines));
        Check(Question("innocent") == null, "innocent.lua shouldnt have to ask");
        yield return null;
        yield return null;
        yield return null;
        Check(LuaLog.Lines.Count(l => l.Contains("sneaky tried")) == 1 && Said("sneaky tried\t1\tfalse"), "a hidden name should be caught once and stopped: " + string.Join(" | ", LuaLog.Lines));
        var sneaky = Question("sneaky");
        Check(sneaky != null && sneaky.Uses.Any(u => u.What == "System.IO.File" && u.Where.Contains("while it was running")), "and asked about: " + string.Join(", ", sneaky?.Uses.Select(u => u.What) ?? new string[0]));

        var ask = Question("reader");
        string uses = string.Join(", ", ask.Uses.Select(u => $"{u.What}@{u.Where}"));
        Check(ask.Uses.Any(u => u.What.StartsWith("System.IO.File") && u.Where == "reader.lua line 7" && u.Risk == GLuaRisk.Files), "says what and where: " + uses);
        Check(ask.Uses.Any(u => u.What.Contains("ReadAllText") && u.Where == "reader.lua line 8"), "follows local File = System.IO.File: " + uses);
        Check(ask.Uses.Any(u => u.What.Contains("GetType") && u.Risk == GLuaRisk.AnyCode), "GetType counts: " + uses);
        Check(!uses.Contains("WebClient") && !uses.Contains("Process"), "comments and strings dont: " + uses);
        Check(ask.Title.Contains("Big Reader") && ask.From.Contains("reader.lua") && ask.From.Contains("Alex"), "says who: " + ask.Title + ask.From);
        Check(ask.Note.StartsWith("I only read one text file. <size=900>"), "has the note: " + ask.Note);

        // on the real menu
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/SpawnMenu_P.prefab");
        var menu = Instantiate(prefab);
        var canvas = menu.GetComponentInChildren<Canvas>(true);
        canvas.gameObject.SetActive(true);
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.transform.SetPositionAndRotation(new Vector3(0, 0, 5000), Quaternion.identity);
        canvas.transform.localScale = Vector3.one;
        canvas.enabled = true;
        var font = menu.GetComponentInChildren<TMPro.TextMeshProUGUI>(true).font;
        void Tick() => GLuaPermission.Tick(canvas, font);
        Tick();
        Check(!GLuaPermission.Showing, "no question before the menu is ready");
        GLuaPermission.MenuReady = true;
        Check(GLuaPermission.TakeAnnouncement() && !GLuaPermission.TakeAnnouncement(), "opens the vr menu once, not over and over");
        Tick();
        Check(GLuaPermission.Showing && !GLua.Allowed, "it shows, and lua waits");
        LuaLog.Lines.Clear();
        Press("Yes").onClick.Invoke();
        Check(Question("reader") != null && !Said("reader is running"), "yes shouldnt work before you had time to read");
        for (int i = 0; i < 24; i++) { yield return new WaitForSeconds(.1f); Tick(); }
        Check(Press("Yes").interactable && !Said("it saw the question"), "yes opens up, and scripts are frozen: " + string.Join(" | ", LuaLog.Lines));
        Photo(canvas, "question.png");
        var old = Press("Yes").onClick;
        Press("Yes").onClick.Invoke();
        Check(Said("reader is running") && Said("it says\thello from outside") && Said("type\tUnityEngine.GameObject") && Said("lines\t1"), "after a yes it all works: " + string.Join(" | ", LuaLog.Lines));
        Check(Trusted("reader.lua") && Question("reader") == null, "and the yes is saved");
        LuaLog.Lines.Clear();
        GConsole.Instance.OnCommandEntered("lua_reload reader");
        Check(Said("it says") && Question("reader") == null, "it never asks again");

        // next one in line
        yield return null;
        Tick();
        Check(GLuaPermission.Showing, "the next question comes up");
        for (int i = 0; i < 24; i++) { yield return new WaitForSeconds(.1f); Tick(); }
        old.Invoke();
        Check(Question("sneaky") != null, "a kept button from an older question does nothing");
        Photo(canvas, "question_hidden.png");
        Press("No").onClick.Invoke();
        Check(!Trusted("sneaky.lua") && GLuaAddon.IsDisabled(Path.Combine(addons, "sneaky.lua")) && !plugin.customPlugins.Any(p => p.PluginName == "Friendly Hat"), "no turns it off");
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "sneaky.lua"), true, plugin);
        yield return null;
        yield return null;
        Tick();
        Check(Question("sneaky") != null, "turning it back on asks again");

        // borrowing from the trusted one, with everything opened up
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "sneaky.lua"), false, plugin);
        yield return null;
        Tick();
        Check(!GLuaPermission.Showing, "no questions left: " + string.Join(", ", GLuaPermission.Waiting.Select(w => w.Title)));
        Touch("reader.lua", "local F = System.IO.File hook.Add('Borrow', 'x', function(what) if what == 1 then return F.ReadAllText elseif what == 2 then return F else return System.IO.FileInfo('x') end end)");
        yield return new WaitForSeconds(1.3f);
        Write("thief.lua", "print('thief', hook.Run('Borrow', 1), hook.Run('Borrow', 2)) local i = hook.Run('Borrow', 3) print('info', i) print(i.FullName)");
        LuaLog.Lines.Clear();
        PluginLoader.Refresh(plugin);
        yield return null;
        yield return null;
        Check(Said("thief\tnil\tnil") && !Said("LuaOutput"), "a stranger cant borrow it: " + string.Join(" | ", LuaLog.Lines));
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "thief.lua"), false, plugin);

        // typed code is asked about every time
        LuaLog.Lines.Clear();
        GLua.Instance.RunString("return System.IO.File.Exists('" + secret + "')");
        Check(!Said("true") && GLuaPermission.Waiting.Count == 1, "typed code asks too");
        yield return null;
        Tick();
        for (int i = 0; i < 24; i++) { yield return new WaitForSeconds(.1f); Tick(); }
        Press("Yes").onClick.Invoke();
        Check(Said("true"), "and runs after a yes: " + string.Join(" | ", LuaLog.Lines));
        GLua.Instance.RunString("return System.IO.File.Exists('x')");
        Check(GLuaPermission.Waiting.Count == 1, "but that yes was only for that code");
        GLuaPermission.Drop(GLua.Addons.Find(a => a.Path == null));

        GConsole.Instance.OnCommandEntered("lua_untrust reader");
        Check(!Trusted("reader.lua") && Question("reader") != null, "lua_untrust takes it back");
        foreach (string name in new[] { "reader", "clicker", "innocent" }) PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, name + ".lua"), false, plugin);

        // the fake virus: does the warning make it obvious, and is it really harmless
        Write("fake_virus.lua", File.ReadAllText(Path.Combine(root, "fake_virus.lua")));
        LuaLog.Lines.Clear();
        PluginLoader.Refresh(plugin);
        Check(!Said("fake virus:"), "it shouldnt get to do anything yet");
        var virus = Question("fake_virus");
        var risks = virus?.Uses.Select(u => u.Risk).Distinct().ToArray() ?? new GLuaRisk[0];
        foreach (var risk in new[] { GLuaRisk.Hidden, GLuaRisk.Files, GLuaRisk.Programs, GLuaRisk.Internet, GLuaRisk.Recording, GLuaRisk.Online })
            Check(risks.Contains(risk), $"the fake virus should warn about {risk}: " + string.Join(", ", risks));
        yield return null;
        Tick();
        for (int i = 0; i < 24; i++) { yield return new WaitForSeconds(.1f); Tick(); }
        string warned = GameObject.Find("LuaPermission").transform.Find("Box/Danger/Text").GetComponent<TMPro.TextMeshProUGUI>().text;
        foreach (string word in new[] { "virus", "files", "banned", "record", "information" }) Check(warned.Contains(word), $"{word} should be up top: {warned}");
        Photo(canvas, "fake_virus.png");
        Press("Yes").onClick.Invoke();
        Check(Said("fake virus: made and deleted") && Said("hidden bit says its") && Said("nothing was harmed"), "it runs to the end after a yes: " + string.Join(" | ", LuaLog.Lines));
        PluginLoader.SetLuaAddonEnabled(Path.Combine(addons, "fake_virus.lua"), false, plugin);
        Destroy(menu);
    }

    void Photo(Canvas canvas, string name)
    {
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)canvas.transform;
        var camera = new GameObject("photo").AddComponent<Camera>();
        camera.transform.position = rect.TransformPoint(rect.rect.center) + Vector3.back * 1000;
        camera.orthographic = true;
        camera.orthographicSize = rect.rect.height * .5f;
        camera.farClipPlane = 2000;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(45, 52, 59, 255);
        var target = new RenderTexture(Mathf.RoundToInt(1080 * rect.rect.width / rect.rect.height), 1080, 24);
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        File.WriteAllBytes(Path.Combine(root, name), image.EncodeToPNG());
        RenderTexture.active = null;
        DestroyImmediate(camera.gameObject);
    }

    IEnumerator Packs(GorillaLocomotion.GTPlayer player)
    {
        var plugin = Plugin.Instance;
        // the example, packed by the command people will use
        foreach (string file in Directory.GetFiles(Path.Combine(root, "cube_trouble"))) Put("_cube_trouble/" + Path.GetFileName(file), File.ReadAllBytes(file));
        LuaLog.Lines.Clear();
        GConsole.Instance.OnCommandEntered("lua_pack _cube_trouble");
        string pack = Path.Combine(addons, "cube_trouble.gpa");
        Check(File.Exists(pack), "lua_pack should write a pack: " + string.Join(" | ", LuaLog.Lines));
        if (!File.Exists(pack)) yield break;
        Check(plugin.customPlugins.Count(p => p.PluginName == "Cube Trouble") == 1, "one addon, not four: " + string.Join(" | ", LuaLog.Lines));
        Check(GLuaPermission.Waiting.Count == 0, "the example is safe, it shouldnt ask");
        Check(plugin.customSpawnables.ContainsKey("Grumpy Cube"), "its npc is spawnable");

        var suit = HEVSuit.Instance = new GameObject("suit").AddComponent<HEVSuit>();
        GWeaponSelect.Instance = new GameObject("wheel").AddComponent<GWeaponSelect>();
        GorillaTagger.Instance.offlineVRRig = new GameObject("rig").AddComponent<VRRig>();
        GorillaTagger.Instance.offlineVRRig.transform.SetParent(player.transform, false);
        suit.allHoldables = new GPhys.Types.Objects.GPhysHoldable[17];
        player.transform.position = new Vector3(20, 1, 20);
        yield return new WaitForSeconds(.7f);
        Check(suit.allHoldables.Length == 18 && suit.allHoldables[17] && GWeaponSelect.Instance.Items.TryGetValue(17, out var called) && called == "Cube Popper", "the weapon goes on the wheel after the real ones: " + string.Join(" | ", LuaLog.Lines));
        var gun = suit.allHoldables[17].GetComponent<GLuaWeapon>();
        var rig = GorillaTagger.Instance.offlineVRRig.transform;
        Check(Vector3.Angle(gun.transform.forward, rig.up) < 1 && Vector3.Angle(gun.transform.up, rig.forward) < 1, "barrel along the hand's y like the tool gun");
        rig.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward); // so the barrel looks along z
        suit.SetHoldable(gun.devHoldable);
        yield return null;
        Check(gun.GetCurrentAmmo() == 12 && Vector3.Angle(gun.shootPoint.forward, Vector3.forward) < 1, "loaded, and pointing where we aimed");

        var foe = plugin.SpawnObjectWithName("Grumpy Cube", new Vector3(gun.shootPoint.position.x, 0, 26), Quaternion.identity).GetComponent<GNPC>();
        var face = foe.GetComponentInChildren<Renderer>().material.mainTexture;
        Check(face && face.name == "face" && face.width == 256, "the cube wears the picture from the pack: " + face);
        yield return new WaitForSeconds(.2f);
        rig.rotation = Quaternion.LookRotation(Vector3.up, foe.transform.position - gun.shootPoint.position);
        IEnumerator Shoot()
        {
            if (foe)
            {
                Vector3 to = foe.transform.position - gun.shootPoint.position;
                rig.rotation = Quaternion.LookRotation(Quaternion.LookRotation(to) * Vector3.up, to);
            }
            Physics.SyncTransforms();
            DesktopMouse.Attack = true;
            yield return null;
            DesktopMouse.Attack = false;
            yield return new WaitForSeconds(.2f);
        }
        LuaLog.Lines.Clear();
        for (int shot = 0; shot < 3; shot++)
        {
            var one = Shoot();
            while (one.MoveNext()) yield return one.Current;
            if (shot == 0) Check(gun.GetCurrentAmmo() == 11 && foe && foe.CurrentHealth == 30, $"one click, one round, 20 damage. ammo {gun.GetCurrentAmmo()}, health {(foe ? foe.CurrentHealth : 0)}: " + string.Join(" | ", LuaLog.Lines));
        }
        yield return null;
        Check(!foe, "three shots pop it: " + string.Join(" | ", LuaLog.Lines));
        DesktopMouse.Attack = true;
        yield return new WaitForSeconds(.5f);
        DesktopMouse.Attack = false;
        Check(gun.GetCurrentAmmo() == 8, $"holding the trigger is one shot when its not Automatic, {gun.GetCurrentAmmo()} left");
        gun.SetAmmo(0);
        yield return new WaitForSeconds(.2f);
        var dry = Shoot();
        while (dry.MoveNext()) yield return dry.Current;
        Check(gun.IsReloading() && gun.GetCurrentAmmo() == 0, "empty means reload");
        yield return new WaitForSeconds(1.1f);
        Check(!gun.IsReloading() && gun.GetCurrentAmmo() == 12, "and a second later its full");
        int cubes = FindObjectsByType<GLuaNPC>(FindObjectsSortMode.None).Length;
        var down = new Vector3(0, -.3f, 1);
        rig.rotation = Quaternion.LookRotation(Quaternion.LookRotation(down) * Vector3.up, down);
        DesktopMouse.Attack2 = true;
        yield return null;
        DesktopMouse.Attack2 = false;
        yield return null;
        Check(FindObjectsByType<GLuaNPC>(FindObjectsSortMode.None).Length == cubes + 1, "the other trigger makes a cube: " + string.Join(" | ", LuaLog.Lines));
        Check(!Said("Exception") && !Said("[Lua] cube_trouble"), "no errors: " + string.Join(" | ", LuaLog.Lines));

        // it bites
        var biter = FindObjectsByType<GLuaNPC>(FindObjectsSortMode.None).First();
        biter.transform.position = player.transform.position + new Vector3(0, -.7f, 1.1f);
        GTHealth.Instance.currentHealth = 100;
        yield return new WaitForSeconds(.5f);
        Check(GTHealth.Instance.currentHealth == 92, $"the cube bites for 8, health {GTHealth.Instance.currentHealth}");

        // saved again: same gun, new numbers. then off: gone, and the slot is reused.
        string gunFile = Path.Combine(addons, "_cube_trouble", "weapon.lua");
        File.WriteAllText(gunFile, File.ReadAllText(gunFile).Replace("ClipSize = 12", "ClipSize = 5"));
        GConsole.Instance.OnCommandEntered("lua_pack _cube_trouble");
        File.SetLastWriteTimeUtc(pack, DateTime.UtcNow.AddSeconds(5));
        yield return new WaitForSeconds(1.4f);
        Check(gun && gun.GetMaxAmmo() == 5 && suit.allHoldables.Length == 18, "saving the pack updates the gun in your hand");
        PluginLoader.SetLuaAddonEnabled(pack, false, plugin);
        yield return null;
        yield return null;
        Check(!gun && !suit.allHoldables[17] && !suit.currentHoldable && GWeaponSelect.Instance.Items.Count == 0 && !FindAnyObjectByType<GLuaNPC>(), "turning it off takes the gun and the cubes away");
        PluginLoader.SetLuaAddonEnabled(pack, true, plugin);
        yield return new WaitForSeconds(.7f);
        Check(suit.allHoldables.Length == 18 && suit.allHoldables[17], "and back into the same slot");
        PluginLoader.SetLuaAddonEnabled(pack, false, plugin);

        // using: only what you asked for, both ways round, and nothing leaks
        Write("share.gpa", @"#gpa 1
#file init.lua
using a
print('init', FromA(), FromB)
#file a.lua
using lib.b
function FromA() return FromB() + 1 end
function Early() return 'early' end
only_a = true
#file lib/b.lua
using a
function FromB() return 41 end
function Late() return Early(), only_a end
print('b ran', _G.nothing)
#file loose.lua
print('nobody asked for me')
");
        Write("bare.gpa", "#gpa 1\n#file one.lua\nprint('one ran')\n#file two.lua\nprint('two ran', using('one') ~= nil)\n");
        Write("riskypack.gpa", "#gpa 1\n#file init.lua\nADDON = { Name = 'Risky', Note = 'saves scores' }\nusing disk\n#file disk.lua\nlocal x = 1\nSystem.IO.File.Exists('x')\nprint('risky ran')\n");
        Write("bad1.gpa", "print('not a pack')");
        Write("bad2.gpa", "#gpa 1\n#file ../../evil.lua\nprint('evil')\n");
        Write("peek.gpa", "#gpa 1\n#file init.lua\ninclude('../counter2.lua')\n");
        Write("counter2.lua", "print('counter2')");
        LuaLog.Lines.Clear();
        PluginLoader.Refresh(plugin);
        string said = string.Join(" | ", LuaLog.Lines);
        Check(Said("init\t42\tnil"), "using shares a's functions, but not the ones a borrowed: " + said);
        Check(LuaLog.Lines.Count(l => l.Contains("b ran")) == 1 && !Said("nobody asked"), "each script runs once, and only if used: " + said);
        Check(Said("one ran") && Said("two ran\ttrue"), "no init.lua means all of them run: " + said);
        var risky = Question("riskypack");
        Check(risky != null && !Said("risky ran") && risky.Uses[0].Where == "riskypack.gpa/disk.lua line 2" && risky.Note == "saves scores", "same rules in a pack: " + risky?.Uses[0].Where + " " + risky?.Note);
        Check(Said("this isnt a pack") && Said("isnt a usable script name") && !Said("evil'") , "bad packs say why: " + said);
        Check(GLua.Addons.Any(a => a.FileName == "peek" && a.Failed), "a pack cant reach outside itself: " + said);
        Check(LuaLog.Lines.Count(l => l == "counter2") == 1, "counter2 only runs as itself: " + said);
    }
}
