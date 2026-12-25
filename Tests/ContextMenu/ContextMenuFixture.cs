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


#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GPhys;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.PlayerAnims;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;
using Menu = GPhys.Types.ContextMenu;

public static class ContextMenuFixture
{
    const int W = 1920, H = 1080;
    static Camera cam;

    public static void Begin()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(nameof(ContextMenuFixture), true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Hook() => EditorApplication.playModeStateChanged += state =>
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(nameof(ContextMenuFixture), false)) EditorApplication.delayCall += Run;
    };

    static void Run()
    {
        string result = "PASS";
        try
        {
            SessionState.SetBool(nameof(ContextMenuFixture), false);
            Physics.simulationMode = SimulationMode.Script;
            Directory.CreateDirectory("Sheets");
            using (var pack = File.OpenRead("context_menu.bin")) DermaSkin.Read(pack);
            Scene();
            Step("every icon a property asks for is in the skin", Icons);
            Step("what the cursor can and can't be on", Hovering);
            Step("props: gravity, freeze, weight, collisions, upright, size, fire, duplicate, remove", Props);
            Step("npcs: kill, gib, heal, god mode, thinking, take control, body groups, skins", Npcs);
            Step("explosives, ragdoll statues, vehicles", Others);
            Step("other people's things are left alone", Ownership);
            Step("property state survives the trip to another player", Networking);
            Step("menus: layout, submenus, clicks, edges of the screen", Menus);
            Step("the bar along the top", Bar);
            Step("holding c, clicking and letting go", Input);
            Step("pictures", Pictures);
            Require(Log.Exceptions == 0, "something threw");
        }
        catch (Exception e) { Debug.LogException(e); result = e.ToString(); }
        File.WriteAllText("result.txt", result);
        EditorApplication.Exit(result == "PASS" ? 0 : 1);
    }

    static void Step(string name, Action test) { test(); Debug.Log("PASS " + name); }
    static void Require(bool ok, string what) { if (!ok) throw new Exception(what); }

    static GameObject Prop(string name, Vector3 at, PrimitiveType shape = PrimitiveType.Cube, bool spawned = true)
    {
        var o = GameObject.CreatePrimitive(shape);
        o.name = name;
        o.transform.position = at;
        if (spawned) { o.AddComponent<Rigidbody>(); Plugin.Instance.createdObjects.Add(o); }
        Physics.SyncTransforms();
        return o;
    }

    static void Scene()
    {
        cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.transform.position = new Vector3(0f, 1.7f, -5f);
        cam.aspect = (float)W / H;
        cam.backgroundColor = new Color(.35f, .45f, .55f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        new GameObject("Sun").AddComponent<Light>().type = LightType.Directional;
        Object.FindFirstObjectByType<Light>().transform.rotation = Quaternion.Euler(45f, 30f, 0f);
        var ground = Prop("Ground", new Vector3(0f, -.5f, 0f), PrimitiveType.Cube, false);
        ground.transform.localScale = new Vector3(40f, 1f, 40f);
        ground.GetComponent<Renderer>().material.color = new Color(.4f, .42f, .38f);
        Physics.SyncTransforms();
    }

    static string[] Labels(PropertyTarget t) => Properties.CreateEntityMenu(t).Options.Select(o => o.spacer ? "-" : o.Text).ToArray();
    static PropertyTarget Target(GameObject o) => new PropertyTarget(o);

    static void Do(GameObject o, string label)
    {
        var option = Properties.CreateEntityMenu(Target(o)).Options.FirstOrDefault(x => x.Text == label);
        Require(option?.OnClick != null, $"{o.name} has no '{label}', only {string.Join(", ", Labels(Target(o)))}");
        option.OnClick();
    }

    static void Pick(GameObject o, string label, string sub)
    {
        var option = Properties.CreateEntityMenu(Target(o)).Options.First(x => x.Text == label).SubMenu.Options.First(x => x.Text == sub);
        option.OnChecked(true);
    }

    static bool Has(GameObject o, string label) => Labels(Target(o)).Contains(label);
    static DMenu.Option Get(GameObject o, string label) => Properties.CreateEntityMenu(Target(o)).Options.First(x => x.Text == label);

    static void Icons()
    {
        Require(Properties.List.Count > 20, "where did the properties go");
        foreach (var p in Properties.List.Values)
            Require(p.MenuIcon == null || DermaSkin.Has(DMenu.IconName(p.MenuIcon)), $"{p.InternalName} wants {p.MenuIcon} and it's not there");
        foreach (string n in new[] { "menu", "hover", "check", "arrow", "radio", "radio_on", "list", "header", "white", "icon64/playermodel", "icon16/arrow_undo", "icon16/arrow_redo", "strip", "icon16/bin", "icon16/bin_empty", "icon16/cancel", "icon16/user" })
            Require(DermaSkin.Has(n), "no " + n);
    }

    static void Hovering()
    {
        var ray = new Ray(new Vector3(0f, 1f, -5f), Vector3.forward);
        Require(Properties.GetHovered(ray) == null, "nothing there");
        var box = Prop("Box", new Vector3(0f, 1f, 3f));
        var you = Prop("You", new Vector3(0f, 1f, -3f), PrimitiveType.Cube, false);
        var hit = Properties.GetHovered(ray);
        Require(hit?.Entity == box, "has to see past you");
        Require(ReferenceEquals(Properties.GetHovered(ray, hit), hit), "same thing, same target");
        var wall = Prop("Wall", new Vector3(0f, 1f, 0f), PrimitiveType.Cube, false);
        Require(Properties.GetHovered(ray) == null, "not through walls");
        wall.GetComponent<Collider>().isTrigger = true;
        Require(Properties.GetHovered(ray)?.Entity == box, "invisible triggers don't count as walls");
        var child = Prop("Child", new Vector3(0f, 1f, 1f), PrimitiveType.Cube, false);
        child.transform.SetParent(box.transform, true);
        Physics.SyncTransforms();
        Require(Properties.GetHovered(ray)?.Entity == box, "a part counts as the whole thing");
        box.transform.position = new Vector3(0f, 1f, 60f);
        Physics.SyncTransforms();
        Require(Properties.GetHovered(ray) == null, "too far");
        foreach (var o in new[] { box, you, wall }) Object.DestroyImmediate(o);
        Plugin.Instance.createdObjects.RemoveAll(o => !o);
    }

    static void Tick(Component c, string method) => c.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(c, null);

    static void Simulate(int steps, params GameObject[] things)
    {
        for (int i = 0; i < steps; i++)
        {
            foreach (var t in things) if (PropertyState.Peek(t)) Tick(PropertyState.Peek(t), "FixedUpdate");
            Physics.Simulate(.02f);
        }
    }

    static void Props()
    {
        var box = Prop("Box", new Vector3(0f, 3f, 2f));
        var body = box.GetComponent<Rigidbody>();
        Require(string.Join(",", Labels(Target(box))) == "Weight,Keep Upright,Ignite,Remove,Disable Collisions,Biggify,Smallify,-,Gravity,Frozen", string.Join(",", Labels(Target(box))));

        Require(Get(box, "Gravity").Checked, "gravity starts on");
        Do(box, "Gravity");
        Simulate(20);
        Require(!body.useGravity && Mathf.Abs(box.transform.position.y - 3f) < .01f && !Get(box, "Gravity").Checked, "no gravity, no falling");
        Do(box, "Gravity");
        Do(box, "Frozen");
        Simulate(20);
        Require(body.isKinematic && Mathf.Abs(box.transform.position.y - 3f) < .01f && Get(box, "Frozen").Checked, "frozen things stay put");
        Do(box, "Frozen");
        Pick(box, "Weight", "500 kg");
        Require(body.mass == 500f && Get(box, "Weight").SubMenu.Options.Single(o => o.Checked).Text == "500 kg", "weight");

        // it should land on the ground and go straight through the other box.
        var other = Prop("Other", new Vector3(0f, .5f, 2f));
        int layer = box.layer;
        Do(box, "Disable Collisions");
        Require(!Has(box, "Disable Collisions") && Has(box, "Enable Collisions"), "swaps to enable");
        Simulate(100);
        Require(Mathf.Abs(box.transform.position.y - .5f) < .05f && Vector3.Distance(other.transform.position, box.transform.position) < .1f,
            $"no collisions: box at {box.transform.position}, other at {other.transform.position}");
        Do(box, "Enable Collisions");
        Require(box.layer == layer && !box.GetComponent<Collider>().hasModifiableContacts, "put back how it was");
        box.transform.position = new Vector3(0f, 3f, 2f);
        body.linearVelocity = Vector3.zero;
        body.mass = 1f;
        other.transform.SetPositionAndRotation(new Vector3(0f, .5f, 2f), Quaternion.identity);
        Simulate(100);
        Require(box.transform.position.y > 1.4f, $"collides again, at {box.transform.position}, other at {other.transform.position}");
        body.mass = 500f;
        Object.DestroyImmediate(other);

        body.useGravity = false;
        body.position = box.transform.position = new Vector3(0f, 5f, 2f);
        body.linearVelocity = body.angularVelocity = Vector3.zero;
        Do(box, "Keep Upright");
        for (int i = 0; i < 10; i++) { body.AddTorque(new Vector3(300f, 200f, 100f), ForceMode.Impulse); Simulate(5, box); }
        Simulate(60, box);
        Require(Vector3.Angle(box.transform.up, Vector3.up) < 2f, "fell over " + Vector3.Angle(box.transform.up, Vector3.up));
        Require(Mathf.Abs(body.angularVelocity.y) > .1f, "it can still spin");
        Do(box, "Stop Keep Upright");
        Require(Has(box, "Keep Upright"), "and off again");
        foreach (float tilt in new[] { 0f, 90f, 179.99f, 180f })
        {
            var spin = PropertyState.Righting(Quaternion.Euler(tilt, 0f, 0f), Vector3.up, Vector3.zero, .02f);
            Require(float.IsFinite(spin.x + spin.y + spin.z) && (tilt == 0f ? spin.magnitude < .01f : spin.magnitude > 1f), $"righting from {tilt} gives {spin}");
        }

        Do(box, "Biggify");
        Require(Mathf.Approximately(PropertyState.Peek(box).Size, 1.25f), "size");
        Grow(box);
        Require(Vector3.Distance(box.transform.localScale, Vector3.one * 1.25f) < .001f, "grew to " + box.transform.localScale);
        for (int i = 0; i < 40 && Has(box, "Biggify"); i++) Do(box, "Biggify");
        Require(!Has(box, "Biggify") && PropertyState.Peek(box).Size <= PropertyState.MaxScale, "there's a limit");
        for (int i = 0; i < 60 && Has(box, "Smallify"); i++) Do(box, "Smallify");
        Require(!Has(box, "Smallify") && PropertyState.Peek(box).Size >= PropertyState.MinScale, "both ways");

        Do(box, "Ignite");
        Require(FlameManager.IsEntityBurning(box) && !Has(box, "Ignite"), "burning");
        Do(box, "Extinguish");
        Require(!FlameManager.IsEntityBurning(box) && Has(box, "Ignite"), "not burning");

        Require(!Has(box, "Duplicate"), "nothing to copy it from");
        Plugin.Instance.allPrefabs.Add(new Plugin.Entry { Prefab = Prop("Box", Vector3.one * 100f, PrimitiveType.Cube, false), SpawnFunc = (p, q) => { var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.AddComponent<Rigidbody>(); o.transform.SetPositionAndRotation(p, q); return o; } });
        Do(box, "Gravity"); Do(box, "Gravity"); Do(box, "Gravity");
        Do(box, "Duplicate");
        var copy = Plugin.Instance.createdObjects.Last();
        Require(copy != box && PropertyState.Peek(copy).Size == PropertyState.Peek(box).Size && !copy.GetComponent<Rigidbody>().useGravity, "the copy is the same");
        Object.DestroyImmediate(copy);

        int sparks = HL2FXLibrary.Instance.sparks;
        var stale = Properties.CreateEntityMenu(Target(box)).Options.First(o => o.Text == "Ignite");
        Do(box, "Remove");
        Require(HL2FXLibrary.Instance.sparks == sparks + 1 && !Plugin.Instance.createdObjects.Contains(box), "removed");
        Object.DestroyImmediate(box);
        stale.OnClick();
        Plugin.Instance.createdObjects.RemoveAll(o => !o);
    }

    static void Grow(GameObject o)
    {
        var state = PropertyState.Peek(o);
        typeof(PropertyState).GetField("growTime", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(state, .9999999f);
        Time.captureDeltaTime = .1f;
        Tick(state, "Update");
        Tick(state, "Update");
    }

    static T Npc<T>(string name, Vector3 at) where T : GNPC
    {
        var o = Prop(name, at, PrimitiveType.Capsule);
        return o.AddComponent<T>();
    }

    static void Npcs()
    {
        var npc = Npc<GNPC>("Combine", new Vector3(0f, 1f, 0f));
        var go = npc.gameObject;
        Require(string.Join(",", Labels(Target(go))) == "Kill,Gib,Heal,Ignite,Remove,Take Control,Biggify,Smallify,-,Thinking,God Mode", string.Join(",", Labels(Target(go))));
        Do(go, "Heal");
        Require(npc.CurrentHealth == 100f && !Has(go, "Heal"), "healed");
        Do(go, "God Mode");
        Require(npc.maxHealth == float.MaxValue && Get(go, "God Mode").Checked, "god");
        Do(go, "God Mode");
        Require(npc.maxHealth == 100f && npc.CurrentHealth == 100f, "mortal again");
        Do(go, "Thinking");
        Require(npc.disableThinking && !Get(go, "Thinking").Checked, "brain off");
        Do(go, "Take Control");
        Require(npc.possessed, "possessed");
        npc.BodyGroups["Shell"] = new GNPC.BodyGroup { Renderers = new[] { go.GetComponent<Renderer>() } };
        Pick(go, "Body Groups", "Shell");
        Require(!go.GetComponent<Renderer>().enabled && PropertyState.Peek(go).GroupIsFlipped("Shell"), "body group off");
        Pick(go, "Body Groups", "Shell");
        Require(go.GetComponent<Renderer>().enabled && !PropertyState.Peek(go).GroupIsFlipped("Shell"), "body group on");
        npc.skins.Add(new GNPC.TestSkin { Name = "Elite; the | white:one" });
        Pick(go, "Skin", "Elite; the | white:one");
        Require(npc.GetCurrentSkin()?.Name == "Elite; the | white:one", "skin");
        Do(go, "Gib");
        Require(npc.gibbed && npc.IsDead && !Has(go, "Kill"), "gibbed");
        var turret = Npc<FloorTurret>("Turret", new Vector3(3f, 1f, 0f)).gameObject;
        Require(Has(turret, "Kill") && !Has(turret, "Gib"), "turrets don't gib");
        Do(turret, "Kill");
        Require(turret.GetComponent<GNPC>().IsDead, "dead");
        foreach (var o in new[] { go, turret }) Object.DestroyImmediate(o);
        Plugin.Instance.createdObjects.RemoveAll(o => !o);
    }

    static void Others()
    {
        var barrel = Prop("Barrel", new Vector3(0f, 1f, 0f), PrimitiveType.Cylinder);
        var bomb = barrel.AddComponent<ExplosiveObject>();
        Do(barrel, "Explode");
        Require(bomb.hasExploded && !Has(barrel, "Explode"), "boom, once");
        var mine = Npc<RollerMine>("Mine", new Vector3(2f, 1f, 0f));
        Do(mine.gameObject, "Explode");
        Require(mine.IsDead, "rollermine");

        var doll = Prop("Doll", new Vector3(-2f, 1f, 0f));
        doll.AddComponent<Ragdoll>();
        foreach (string n in new[] { "arm", "leg", "helper" })
        {
            var part = Prop(n, new Vector3(-2f, 2f, 0f), PrimitiveType.Cube, false);
            part.AddComponent<Rigidbody>();
            part.transform.SetParent(doll.transform, true);
        }
        Require(!Has(doll, "Biggify") && !Has(doll, "Keep Upright"), "not for ragdolls");
        Do(doll, "Make Statue");
        Require(doll.GetComponentsInChildren<FixedJoint>().Length == 2 && Has(doll, "Un-Statue"), "two welds, none on the helper");
        Do(doll, "Un-Statue");
        Require(Has(doll, "Make Statue"), "not a statue");

        var car = Prop("Car", new Vector3(5f, 1f, 0f));
        car.AddComponent<GVehicle>();
        Do(car, "Get In");
        Require(car.GetComponent<GVehicle>().entered && !Has(car, "Frozen"), "in the car");
        foreach (var o in new[] { barrel, mine.gameObject, doll, car }) Object.DestroyImmediate(o);
        Plugin.Instance.createdObjects.RemoveAll(o => !o);
    }

    static void Ownership()
    {
        var box = Prop("Box", new Vector3(0f, 1f, 0f));
        box.AddComponent<NetworkedObject>().isMine = false;
        var menu = Properties.CreateEntityMenu(Target(box));
        Require(menu.Options.Count == 1 && menu.Options[0].Text == "KLEINER owns this" && !menu.Options[0].Enabled, "hands off");
        box.GetComponent<NetworkedObject>().isMine = true;
        var ignite = Properties.CreateEntityMenu(Target(box)).Options.First(o => o.Text == "Ignite");
        box.GetComponent<NetworkedObject>().isMine = false;
        ignite.OnClick();
        Require(!FlameManager.IsEntityBurning(box), "lost it while the menu was open");

        Properties.Add("TestThing", new Property { MenuLabel = "From An Addon", Order = 1, Filter = t => t.IsProp, AnyOwner = true, Action = t => t.Entity.name = "clicked" });
        Do(box, "From An Addon");
        Require(box.name == "clicked", "addons can add things");
        Properties.Remove("testthing");
        Require(!Has(box, "From An Addon"), "and take them away");
        Object.DestroyImmediate(box);
        Plugin.Instance.createdObjects.RemoveAll(o => !o);
    }

    static void Networking()
    {
        var mine = Prop("Mine", new Vector3(0f, 1f, 0f));
        var theirs = Prop("Theirs", new Vector3(5f, 1f, 0f));
        var a = mine.AddComponent<GNPC>();
        var b = theirs.AddComponent<GNPC>();
        foreach (var npc in new[] { a, b })
        {
            npc.BodyGroups["Shell, left"] = new GNPC.BodyGroup { Renderers = new[] { npc.GetComponent<Renderer>() } };
            npc.skins.Add(new GNPC.TestSkin { Name = "a;b|c:d,e" });
        }
        void Send()
        {
            var data = new Dictionary<string, object>();
            PropertyState.Of(mine).OnGPhysSerializeView(data);
            string text = (string)data[PropertyState.Key];
            Require(!text.Contains(';') && !text.Contains(':'), "that would break the packet: " + text);
            PropertyState.Receive(theirs, data);
            Require(PropertyState.Peek(theirs).Write() == text, $"sent {text}, got {PropertyState.Peek(theirs).Write()}");
        }
        var s = PropertyState.Of(mine);
        s.SetGravity(false); s.SetCollisions(false); s.SetUpright(true); s.Resize(1.25f); s.Resize(1.25f); s.FlipGroup("Shell, left"); s.SetSkin("a;b|c:d,e");
        Send();
        var r = PropertyState.Peek(theirs);
        Require(!theirs.GetComponent<Rigidbody>().useGravity && r.CollisionsOff && r.Upright && Mathf.Approximately(r.Size, 1.5625f) && !theirs.GetComponent<Renderer>().enabled && b.GetCurrentSkin().Name == "a;b|c:d,e", "it all arrived");
        FlameManager.IgniteEntity(mine, false); FlameManager.IgniteEntity(theirs, false);
        s.Douse();
        Send();
        Require(!FlameManager.IsEntityBurning(theirs), "put out over there too");
        s.SetGravity(true); s.SetCollisions(true); s.SetUpright(false); s.Resize(.8f); s.FlipGroup("Shell, left");
        Send();
        Require(theirs.GetComponent<Rigidbody>().useGravity && !r.CollisionsOff && !r.Upright && theirs.GetComponent<Renderer>().enabled, "and back");
        string before = r.Write();
        foreach (string junk in new[] { "", "|", "||||", "g|NaN|0||", "g|1|-1||", "g|x|0||", "g|1|0|", "g|Infinity|0||" }) r.Read(junk);
        Require(r.Write() == before, "junk gets ignored");
        r.Read("|9999|0||");
        Require(r.Size == PropertyState.MaxScale, "nobody gets to send a planet");
        foreach (var o in new[] { mine, theirs }) Object.DestroyImmediate(o);
        Plugin.Instance.createdObjects.RemoveAll(o => !o);
    }

    static void Mouse(Vector2 at, bool down = false, bool up = false, bool right = false, float wheel = 0f)
    {
        DMenu.SetScreen(W, H, at);
        DMenu.Think(down, up, right, wheel);
    }

    static void Menus()
    {
        int clicked = 0;
        bool ticked = false;
        DMenu Make()
        {
            var m = new DMenu();
            m.AddOption("One", () => clicked++).Icon = "icon16/bomb.png";
            m.AddSpacer();
            var sub = m.AddSubMenu("More");
            sub.AddOption("Inside", () => clicked += 10);
            m.AddCheck("Tick", false, on => ticked = on);
            m.AddOption("Nope", () => clicked += 1000).Enabled = false;
            return m;
        }
        var menu = Make();
        DMenu.SetScreen(W, H, new Vector2(100f, 100f));
        menu.Open();
        Require(menu.Rect.position == new Vector2(100f, 100f) && menu.Rect.height == 89f && menu.Rect.width >= 100f, "rect " + menu.Rect);
        var one = menu.MiddleOf(menu.Options[0]);
        Mouse(one, down: true);
        Require(clicked == 0 && DMenu.Current == menu, "it's the release that counts");
        Mouse(one, up: true);
        Require(clicked == 1 && DMenu.Current == null, "clicked and closed");

        menu.Open();
        Mouse(one, down: true);
        Mouse(menu.MiddleOf(menu.Options[4]), up: true);
        Require(clicked == 1 && DMenu.Current == menu, "dragged off it");
        Mouse(menu.MiddleOf(menu.Options[2]));
        Require(menu.OpenedSubMenu != null && menu.OpenedSubMenu.Rect.x == menu.Rect.xMax - 3f, "submenu opens on hover");
        var inside = menu.OpenedSubMenu.MiddleOf(menu.OpenedSubMenu.Options[0]);
        Mouse(inside, down: true); Mouse(inside, up: true);
        Require(clicked == 11 && DMenu.Current == null, "clicked inside");

        menu.Open();
        var tick = menu.MiddleOf(menu.Options[3]);
        Mouse(tick, right: true);
        Require(ticked && menu.Options[3].Checked && DMenu.Current == menu, "right click ticks it and stays");
        Mouse(menu.MiddleOf(menu.Options[4]), down: true); Mouse(menu.MiddleOf(menu.Options[4]), up: true);
        Require(clicked == 11 && DMenu.Current == menu, "greyed out");
        Mouse(new Vector2(1500f, 900f), down: true);
        Require(DMenu.Current == null, "clicking away closes it");

        menu.Open(W - 5f, H - 5f);
        Require(menu.Rect.xMax <= W && menu.Rect.yMax <= H, "stays on the screen");
        Mouse(menu.MiddleOf(menu.Options[2]));
        Require(menu.OpenedSubMenu.Rect.xMax <= menu.Rect.x + 4f, "submenu goes left when there's no room");
        DMenu.CloseAll();

        var tall = new DMenu();
        for (int i = 0; i < 100; i++) tall.AddOption("row " + i, () => clicked = -1);
        tall.Open(100f, 0f);
        Require(tall.Rect.height == 972f, "tall ones stop at 90%");
        for (int i = 0; i < 60; i++) Mouse(tall.Rect.center, wheel: -120f);
        Require(Mathf.Abs(tall.MiddleOf(tall.Options[99]).y - (tall.Rect.yMax - 11f)) < 1f, "and scroll to the end");
        DMenu.CloseAll();
    }

    static void Bar()
    {
        var bar = Menu.MenuBar;
        void Go(Vector2 at, bool down = false, bool up = false)
        {
            DMenu.SetScreen(W, H, at);
            bool taken = DMenu.Think(down, up, false, 0f);
            bar.Think(W, H, at, down, taken);
        }
        Go(Vector2.one * 500f);
        var npcs = bar.ButtonAt("NPCs").center;
        Go(npcs);
        Require(DMenu.Current == null && bar.Hovering, "hovering isn't clicking");
        Go(npcs, down: true); Go(npcs, up: true);
        Require(bar.Opened == "NPCs" && DMenu.Current.Rect.y == 30f, "click opens it underneath");
        var think = DMenu.Current.MiddleOf(DMenu.Current.Options[0]);
        Go(think, down: true); Go(think, up: true);
        Require(GNPC.globalDisableThinking && DMenu.Current == null, "all brains off");
        Go(npcs, down: true); Go(npcs, up: true);
        Require(DMenu.Current.Options[0].Checked, "and it remembers");
        GNPC.globalDisableThinking = false;
        Go(bar.ButtonAt("Drawing").center);
        Require(bar.Opened == "Drawing", "slides over to the next one");
        Go(bar.ButtonAt("Drawing").center, down: true);
        Require(bar.Opened == null && DMenu.Current == null, "clicking it again closes it");
        Go(bar.ButtonAt("Drawing").center, up: true);
        NetworkSystem.Instance = new NetworkSystem { InRoom = true };
        ModdingLockedMeasures.isInModdedLobby = false;
        Go(bar.ButtonAt("Player").center, down: true);
        Require(!DMenu.Current.Options.First(o => o.Text == "Noclip").Enabled, "no noclip in normal lobbies");
        ModdingLockedMeasures.isInModdedLobby = true;
        NetworkSystem.Instance = null;
        Go(Vector2.one * 500f, down: true);
        Require(bar.Opened == null, "clicking away closes it");
        bar.AddMenu("NPCs", m => m.AddOption("From An Addon"));
        Go(npcs, down: true);
        Require(DMenu.Current.Options.Last().Text == "From An Addon" && DMenu.Current.Options.Count > 3, "addons can add to it");
        bar.AddMenu("Mine", m => { });
        bar.RemoveMenu("Mine");
        DMenu.CloseAll();
        bar.Close();
    }

    static void Input()
    {
        var keys = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
        var go = new GameObject("menu");
        var menu = go.AddComponent<Menu>();
        menu.enabled = false; menu.enabled = true;
        void Frame(bool c, Vector2 at, bool left = false, bool right = false)
        {
            InputSystem.QueueStateEvent(keys, c ? new KeyboardState(Key.C) : new KeyboardState());
            var state = new MouseState { position = at };
            if (left) state = state.WithButton(MouseButton.Left);
            if (right) state = state.WithButton(MouseButton.Right);
            InputSystem.QueueStateEvent(mouse, state);
            InputSystem.Update();
            Tick(menu, "Update");
        }
        void Wait() => typeof(Menu).GetField("openedAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(menu, Time.unscaledTime - 1f);
        var middle = new Vector2(Screen.width, Screen.height) / 2f;
        Frame(false, middle);
        Require(!Menu.IsOpen, "closed");
        Frame(true, middle);
        Require(Menu.IsOpen && Cursor.lockState == CursorLockMode.None, "c opens it");
        Frame(false, middle);
        Require(Menu.IsOpen, "a quick tap doesn't flash it");
        Wait();
        int swallows = DesktopMouse.swallows;
        Frame(false, middle);
        Require(!Menu.IsOpen && DesktopMouse.swallows == swallows + 1, "letting go closes it and eats the click");

        Frame(true, middle); Wait(); Frame(true, middle); Frame(true, middle);
        HEVSuit.Instance.currentHoldable = null;
        Frame(true, middle);
        Plugin.Instance.menuEnabled = true;
        Frame(true, middle);
        Require(!Menu.IsOpen, "the spawn menu wins");
        Plugin.Instance.menuEnabled = false;
        Frame(true, middle);
        Require(!Menu.IsOpen, "still holding c from before doesn't count");
        Object.DestroyImmediate(go);
        InputSystem.RemoveDevice(keys);
        InputSystem.RemoveDevice(mouse);
    }

    static void Pictures()
    {
        Plugin.Instance.allPrefabs.Clear();
        var barrel = Prop("Barrel", new Vector3(-1.6f, 1f, 1f), PrimitiveType.Cylinder);
        barrel.AddComponent<ExplosiveObject>();
        barrel.GetComponent<Renderer>().material.color = new Color(.7f, .15f, .1f);
        var npc = Npc<GNPC>("Npc", new Vector3(.4f, 1f, 1f));
        npc.GetComponent<Renderer>().material.color = new Color(.3f, .35f, .5f);
        npc.BodyGroups["Shell"] = new GNPC.BodyGroup { Renderers = new[] { npc.GetComponent<Renderer>() } };
        var head = Prop("Head", new Vector3(.4f, 2.1f, .8f), PrimitiveType.Sphere, false);
        head.transform.localScale = Vector3.one * .7f;
        head.transform.SetParent(npc.transform, true);
        Shoot("barrel", W, H, barrel, null, false, null);
        Shoot("npc", W, H, npc.gameObject, "Body Groups", true, null);
        Shoot("npc_4k", 3840, 2160, npc.gameObject, "Body Groups", true, null);
        Shoot("bar", W, H, null, null, true, null);
        // third person: the picture comes from somewhere the camera isn't.
        Shoot("outside", W, H, barrel, null, false, new Pose(new Vector3(3f, 3f, -5f), Quaternion.Euler(15f, -30f, 0f)));
    }

    static void Shoot(string name, int w, int h, GameObject on, string hover, bool tool, Pose? outside)
    {
        var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        var from = outside ?? new Pose(cam.transform.position, cam.transform.rotation);
        var home = new Pose(cam.transform.position, cam.transform.rotation);
        cam.targetTexture = target;
        cam.transform.SetPositionAndRotation(from.position, from.rotation);
        Physics.SyncTransforms();
        cam.Render();
        Vector3 at = on ? cam.WorldToScreenPoint(on.transform.position) : default;
        cam.transform.SetPositionAndRotation(home.position, home.rotation);
        var flat = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(target, flat);
        var cursor = new Vector2(at.x, h - at.y);
        DMenu.SetScreen(w, h, cursor);
        var bar = Menu.MenuBar;
        bar.Close();
        bar.Think(w, h, default, false, true);
        var menu = on ? Properties.CreateEntityMenu(Target(on)) : null;
        if (on) menu.Open();
        else bar.Think(w, h, bar.ButtonAt("Drawing").center, true, false);
        if (hover != null)
        {
            DMenu.SetScreen(w, h, menu.MiddleOf(menu.Options.First(o => o.Text == hover)));
            DMenu.Think(false, false, false, 0f);
        }
        var icons = (IReadOnlyList<DesktopIcon>)typeof(Menu).GetField("desktop", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Menu).TypeHandle);
        var panels = new ContextMenuPanels();
        if (tool) { panels.PanelTitle = "Tool Gun"; panels.Rows = ToolGun.ToolNames; panels.SelectedRow = 1; }
        panels.Layout(w, h, cursor, icons, true);

        RenderTexture.active = flat;
        if (on) using (var halo = new HoverHalo()) halo.Paint(on, cam, from, w, h, 0f);
        Require(RenderTexture.active == flat, "give the target back");
        bool srgb = GL.sRGBWrite;
        GL.sRGBWrite = false;
        GL.PushMatrix();
        GL.LoadPixelMatrix(0f, w, h, 0f);
        panels.Paint();
        bar.Paint();
        DMenu.PaintAll();
        GL.PopMatrix();
        GL.sRGBWrite = srgb;
        var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
        shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        File.WriteAllBytes($"Sheets/{name}.png", shot.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        DMenu.CloseAll();
    }
}
#endif
