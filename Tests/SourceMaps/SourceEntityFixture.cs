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

using System;
using System.Collections.Generic;
using System.Linq;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Maps.Source;
using UnityEngine;

// the phase 12 entity checks. each one builds its own little map so they also run without loading a bsp.
public static partial class SourceMapFixture
{
    private sealed class EntityLab : IDisposable
    {
        internal readonly GameObject Root;
        internal readonly SourceEntityIO Io;
        internal readonly GameObject Player;
        private readonly Dictionary<string, SourceEntityIO.Actor> counters = new();

        internal EntityLab(GameObject player, string name)
        {
            Player = player;
            Root = new GameObject(name);
            Io = Root.AddComponent<SourceEntityIO>();
        }

        internal SourceEntityIO.Actor Add(string kind, string keys = "", GameObject obj = null)
        {
            if (obj) obj.transform.SetParent(Root.transform, true);
            return Io.Add(SourceBsp.ReadEntities($"{{ 'classname' '{kind}' {keys} }}".Replace('\'', '"'))[0], obj);
        }

        // a solid cube the size of a crate. source units and source axes for the position.
        internal SourceEntityIO.Actor Box(string kind, string name, Vector3 origin, string keys = "", float mass = 20f)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.position = SourceBsp.World(origin);
            obj.transform.localScale = Vector3.one * (32f * SourceBsp.Units);
            var actor = Add(kind, FormattableString.Invariant(
                $"'targetname' '{name}' 'model' 'models/box.mdl' 'origin' '{origin.x} {origin.y} {origin.z}' {keys}"), obj);
            if (obj.TryGetComponent<Rigidbody>(out var body)) { body.mass = mass; body.useGravity = false; }
            return actor;
        }

        internal string Count(string output, string counter, int amount = 1)
        {
            if (!counters.ContainsKey(counter)) counters.Add(counter, Add("math_counter", $"'targetname' '{counter}'"));
            return $"'{output}' '{counter},Add,{amount},0,-1'";
        }

        internal string Store(string output, string counter)
        {
            if (!counters.ContainsKey(counter)) counters.Add(counter, Add("math_counter", $"'targetname' '{counter}'"));
            return $"'{output}' '{counter},SetValue,,0,-1'";
        }

        internal float Value(string counter) => counters[counter].Value;
        internal void Send(SourceEntityIO.Actor actor, string input, string value = "") => Io.Input(actor, input, value, Player);

        public void Dispose() { if (Root) UnityEngine.Object.DestroyImmediate(Root); }
    }

    private static GameObject FixturePlayer()
    {
        var player = new GameObject("Fixture player");
        player.AddComponent<AudioListener>();
        player.AddComponent<CapsuleCollider>();
        player.transform.position = Vector3.up * 2000f;
        return player;
    }

    private static async Awaitable Steps(int count)
    {
        for (int i = 0; i < count; i++) await Awaitable.FixedUpdateAsync();
    }

    // runs everything before it complains, so one unity start shows every broken family.
    private static async Awaitable VerifyEntityFamilies(GameObject player)
    {
        var families = new (string Name, Func<GameObject, Awaitable> Run)[]
        {
            ("sensors", VerifySensors),
            ("scene lists and markers", VerifySceneListsAndMarkers),
            ("constraint anchors", VerifyConstraintAnchors),
            ("model rigs", VerifyRigs),
            ("tanks", VerifyTanks),
            ("special tanks", VerifySpecialTanks),
            ("snipers", VerifySniper),
            ("model mobs", VerifyModelMobs),
            ("weapon hooks", VerifyWeaponHooks),
            ("munitions", VerifyMunitions),
            ("launchers", VerifyLaunchers),
            ("mines", VerifyMines),
            ("vehicle drivers", VerifyVehicleDrivers),
            ("cranes", VerifyCranes),
            ("rides", VerifyRides),
            ("pods", VerifyPods),
            ("crane seat", VerifyCraneSeat),
            ("map trucks", VerifyMapTrucks),
            ("tank trains", VerifyTankTrains),
            ("advisors", VerifyAdvisors),
            ("force devices", VerifyForceDevices),
            ("conversions", VerifyConversions),
            ("ragdoll magnets", VerifyRagdollMagnets),
            ("cannisters", VerifyCannisters),
            ("motion triggers", VerifyMotionTriggers),
            ("player rules", VerifyPlayerRules),
            ("vehicle clips", VerifyVehicleClips),
            ("weapon dissolver", VerifyWeaponDissolve),
            ("particle systems", VerifyParticleSystems),
            ("bundled effects", VerifyBundledEffects),
            ("moving props", VerifyMovingProps),
            ("strider nodes", VerifyStriderNodes),
            ("finale fights 10b", p => VerifyFinaleFights(p, "d3_c17_10b")),
            ("finale fights 13", p => VerifyFinaleFights(p, "d3_c17_13")),
            ("fire once relays", VerifyFireOnceRelay),
            ("beam textures", VerifyBeamTextures),
            ("material proxies", VerifyMaterialProxies),
            ("collision deals", VerifyCollisionDeals),
            ("hinges", VerifyHinges),
            ("ropes", VerifyRopes),
            ("magnusson", VerifyMagnusson),
            ("music", VerifyMusic),
            ("node walking", VerifyNodeWalking),
            ("energy cores", VerifyEnergyCores)
        };
        // GPHYS_ENTITY_PART "0/2" and "1/2" let two unitys share the list. no variable, everything runs.
        string[] part = (Environment.GetEnvironmentVariable("GPHYS_ENTITY_PART") ?? "0/1").Split('/');
        int turn = int.Parse(part[0]), parts = int.Parse(part[1]);
        families = families.Where((_, i) => i % parts == turn).ToArray();
        // GPHYS_ENTITY_ONLY "cranes,mines" is for chasing one bug without waiting for the other twenty.
        string only = Environment.GetEnvironmentVariable("GPHYS_ENTITY_ONLY");
        if (!string.IsNullOrEmpty(only)) families = families.Where(family => only.Split(',').Contains(family.Name)).ToArray();
        Debug.Log("Entity families in this run: " + string.Join(", ", families.Select(family => family.Name)) + ".");
        var broken = new List<string>();
        foreach (var family in families)
        {
            try { await family.Run(player); }
            catch (Exception error)
            {
                Debug.LogException(error);
                broken.Add(family.Name + ": " + error.Message);
            }
        }
        Require(broken.Count == 0, "Entity families failed:\n" + string.Join("\n", broken));
    }

    // c_rope.cpp: fixed steps, five seconds of sagging up front, 100 units less slack than the key says.
    private static async Awaitable VerifyRopes(GameObject player)
    {
        var root = new GameObject("rope test");
        var io = root.AddComponent<SourceEntityIO>();
        var report = new List<string>();
        foreach (var (slack, sag) in new[] { (0f, .0f), (100f, .72f), (200f, 2.7f) })
        {
            var from = new GameObject("from").transform;
            var to = new GameObject("to").transform;
            from.SetParent(root.transform, false);
            to.SetParent(root.transform, false);
            from.position = new Vector3(0f, 900f, 0f);
            to.position = new Vector3(8f, 900f, 0f);
            var obj = new GameObject("rope");
            obj.SetActive(false);
            obj.transform.SetParent(root.transform, false);
            var rope = obj.AddComponent<Rope>();
            rope.StartPoint = from;
            rope.EndPoint = to;
            rope.Segments = 9;
            rope.Smoothing = 2;
            rope.Slack = (slack - 100f) * SourceBsp.Units;
            rope.GravityScale = 750f * SourceBsp.Units / 9.81f;
            rope.StartSettled = true;
            obj.SetActive(true);
            rope.enabled = false;
            var line = obj.GetComponent<LineRenderer>();
            rope.Advance(0f);
            var before = new Vector3[line.positionCount];
            var now = new Vector3[line.positionCount];
            line.GetPositions(before);
            Require(before.Length == 28 && before[0] == from.position && before[27] == to.position, "a rope is not tied to its ends");
            float low = 900f - before.Min(point => point.y), sway = 0f;
            for (int i = 0; i < 400; i++)
            {
                rope.Advance(i % 7 == 0 ? .05f : i % 3 == 0 ? 1f / 45f : 1f / 144f);
                line.GetPositions(now);
                for (int j = 0; j < now.Length; j++) sway = Mathf.Max(sway, Vector3.Distance(before[j], now[j]));
            }
            report.Add($"slack {slack:0} hangs {low:0.00} m and drifts {sway * 1000f:0.0} mm");
            Require(sway < .01f, "a rope nobody touches keeps moving: " + report.Last());
            if (slack == 0f) Require(low < .2f, "a tight cable sags: " + report.Last());
            if (slack == 100f) Require(Mathf.Abs(low - sag) < .1f, "a rope hangs at the wrong height: " + report.Last());

            to.position += Vector3.right * .5f + Vector3.up;
            rope.Advance(1f / 90f);
            line.GetPositions(now);
            Require(now[27] == to.position, "a rope lags behind the thing it is tied to");
            rope.DetachPoint(1);
            for (int i = 0; i < 300; i++) rope.Advance(1f / 90f);
            line.GetPositions(now);
            Require(now[27].y < 895f, "a cut rope did not fall");
        }
        UnityEngine.Object.Destroy(root);
        await Awaitable.NextFrameAsync();
        Debug.Log("Source ropes verified: " + string.Join(", ", report) + ".");
    }

    // real hl2 doors: the collision has to sit where the door is drawn, and leave when the door does.
    private static async Awaitable VerifyMovingProps(GameObject player)
    {
        var geometry = RealContent().Geometry;
        using var lab = new EntityLab(player, "moving prop fixture");
        typeof(SourceEntityIO).GetField("visualGeometry", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(lab.Io, geometry);
        var story = new List<string>();
        int slot = 0;
        foreach (var (model, open, pieces) in new[] { ("models/props_combine/combine_door01.mdl", "Open", 3), ("models/combine_gate_citizen.mdl", "Open", 3),
            ("models/combine_gate_vehicle.mdl", "Open", 5), ("models/props_lab/elevatordoor.mdl", "open", 2) })
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(model);
            Vector3 origin = Vector3.up * 3000f + Vector3.right * (60f * slot++);
            var obj = geometry.SpawnModel(model, 0, origin, Quaternion.identity, true);
            Require(obj, name + " did not load.");
            Physics.SyncTransforms();
            Bounds Solid() => obj.GetComponentsInChildren<MeshCollider>().Select(part => part.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            Bounds drawn = obj.GetComponent<MeshRenderer>().bounds, solid = Solid();
            // frames and hinges have no collision, but nothing may poke out of what you can see.
            var room = drawn;
            room.Expand(.15f);
            Require(room.Contains(solid.min) && room.Contains(solid.max), $"{name} blocks {solid} but is drawn at {drawn}.");
            var actor = lab.Add("prop_dynamic", $"'targetname' '{name}' 'model' '{model}' " + lab.Count("OnAnimationBegun", name + " begun") + " " +
                lab.Count("OnAnimationDone", name + " done"), obj);
            lab.Send(actor, "SetAnimation", open);
            var rig = obj.GetComponent<SourceRig>();
            Require(rig && rig.Playing && lab.Value(name + " begun") == 1, name + " ignored SetAnimation.");
            Physics.SyncTransforms();
            var parts = obj.GetComponentsInChildren<MeshCollider>();
            var shut = Solid();
            Require(parts.Length >= pieces && Vector3.Distance(shut.center, solid.center) < .05f && Vector3.Distance(shut.size, solid.size) < .05f,
                $"{name} jumped from {solid} to {shut} with {parts.Length} pieces when its bones took over.");
            var before = parts.Select(part => part.bounds.center).ToArray();
            float deadline = Time.time + 25f;
            Time.timeScale = 8f;
            try { while (rig.Playing && Time.time < deadline) await Awaitable.NextFrameAsync(); }
            finally { Time.timeScale = 1f; }
            Physics.SyncTransforms();
            float moved = parts.Select((part, i) => Vector3.Distance(part.bounds.center, before[i])).Max();
            Require(!rig.Playing && lab.Value(name + " done") == 1 && moved > .3f, $"{name} opened but its collision only moved {moved:0.00} m.");
            lab.Send(actor, "DisableCollision");
            Require(parts.All(part => !part.enabled), name + " kept a piece solid after DisableCollision.");
            lab.Send(actor, "EnableCollision");
            Require(parts.All(part => part.enabled), name + " did not come back after EnableCollision.");
            story.Add($"{name} {parts.Length} pieces moved {moved:0.0} m");
        }
        Debug.Log("Source moving props verified: " + string.Join(", ", story) + ".");
    }

    // valve's own graphs. every place a map sends a strider has to be reachable over its nodes, at walking speed.
    private static async Awaitable VerifyStriderNodes(GameObject player)
    {
        var story = new List<string>();
        foreach (var (file, goal, chain) in new[] { ("d3_c17_11", "stridernode_1", 2), ("d3_c17_13", "strider_path_sw", 4), ("d3_c17_13", "strider_path_nw", 4), ("ep2_outland_12", "striderpath_river", 1) })
        {
            var maps = SteamSourceMaps.Discover();
            var map = maps.FirstOrDefault(entry => System.IO.Path.GetFileName(entry.Path) == file + ".bsp");
            if (map == null) { Debug.LogWarning(file + " is not installed, skipping its striders."); continue; }
            var bsp = map.Read();
            using var content = new SourceContent(Array.Empty<byte>(), map.Mounts, made => made);
            var graph = SourceStriderGraph.Load(content.Read("maps/graphs/" + bsp.MapName + ".ain"), bsp.Entities);
            Require(graph != null && graph.Count >= 20, $"{file} gave up {graph?.Count ?? 0} strider nodes.");

            using var lab = new EntityLab(player, "strider node fixture");
            lab.Io.CreateNpc = entity =>
            {
                var obj = new GameObject(entity.Kind);
                obj.transform.SetParent(lab.Root.transform, false);
                obj.transform.SetPositionAndRotation(entity.Position, entity.Keys.Rotation);
                return obj.AddComponent<GPhys.Types.Objects.Strider>();
            };
            SourceEntityIO.Actor strider = null;
            foreach (var entity in bsp.Entities)
                if (SourceStriderGraph.IsNode(entity)) lab.Io.Add(entity);
                else if (entity.Kind == "npc_strider" && strider == null) { entity.Keys["spawnflags"] = "0"; strider = lab.Io.Add(entity); }
            lab.Io.StartMap();
            await Awaitable.NextFrameAsync();
            Require(strider?.Npc && strider.Path != null, file + " did not give its strider a path to follow.");
            strider.Path.Router = (to, roam) => graph.Route(strider.Npc.transform.position, to);
            var body = strider.Npc.transform;
            lab.Send(strider, "SetTargetPath", goal);
            Require(strider.Path.Active, $"{file} dropped SetTargetPath {goal}, a strider node.");
            const float step = .1f;
            float speed = 1.8f, height = body.position.y, clock = 0f, far = 0f;
            var visited = new HashSet<Transform>();
            var nodes = lab.Io.Actors.Where(actor => SourceStriderGraph.IsNode(actor.Entity)).Select(actor => actor.Object.transform.position).ToArray();
            while (strider.Path.Active && visited.Count < chain && clock < 3000f)
            {
                var node = strider.Path.Node;
                Vector3 was = body.position;
                strider.Path.StepStrider(speed, height, step);
                float moved = Vector3.Distance(was, body.position);
                Require(moved <= speed * step + .001f, $"{file} strider covered {moved / step:0.0} m/s.");
                clock += step;
                strider.Path.Advance(clock);
                if (strider.Path.Node != node) visited.Add(node);
            }
            Require(visited.Count >= Mathf.Min(chain, 1) && clock < 3000f, $"{file} strider only reached {visited.Count} of {chain} on the way to {goal} in {clock:0}s.");
            // out of orders: it stays put, and only ever roams along nodes.
            lab.Send(strider, "ClearTargetPath");
            Vector3 rest = body.position;
            for (int i = 0; i < 20; i++) strider.Path.StepStrider(speed, height, step);
            Require(!strider.Path.Active && Vector3.Distance(rest, body.position) < .001f, file + " strider wandered off without a path.");
            Vector3 away = nodes.OrderByDescending(node => (node - rest).sqrMagnitude).First();
            strider.Path.Roam(away);
            Require(strider.Path.Moving, file + " strider can't hunt over its nodes.");
            for (int i = 0; i < 20000 && strider.Path.Moving; i++) strider.Path.StepStrider(speed, height, step);
            float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            far = Flat(away, body.position);
            // d3_c17_13 has two nodes with no links at all, so "as close as the lines go" is all anyone can ask there.
            Require(far < (file == "d3_c17_13" ? Flat(away, rest) * .5f : 1f) && nodes.Min(node => Flat(node, body.position)) < 1f,
                $"{file} strider stopped {far:0.0} m short of where it was hunting.");
            story.Add($"{file} {goal} via {graph.Count} nodes in {clock:0}s");
        }
        Require(story.Count > 0, "No strider map is installed.");
        Debug.Log("Source strider nodes verified: " + string.Join(", ", story) + ".");
    }

    // the two big ones with their real walls in. every flyer flies its whole order and every strider walks every order the map has for it.
    private static async Awaitable VerifyFinaleFights(GameObject player, string file)
    {
        var story = new List<string>();
        {
            var map = SteamSourceMaps.Discover().FirstOrDefault(entry => System.IO.Path.GetFileName(entry.Path) == file + ".bsp");
            Require(map != null, file + " is not installed.");
            var bsp = map.Read();
            using var geometry = new SourceGeometry(bsp, map.Mounts, UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(GoldSrcGeometry.GraphPath),
                UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(SourceHdr.SurfaceAssetPath), UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(SourceHdr.SkyAssetPath));
            var io = geometry.Root.AddComponent<SourceEntityIO>();
            io.CreateNpc = entity =>
            {
                var obj = new GameObject(entity.Kind);
                obj.transform.SetParent(geometry.Root.transform, false);
                obj.transform.SetPositionAndRotation(entity.Position, entity.Keys.Rotation);
                return entity.Kind == "npc_strider" ? obj.AddComponent<GPhys.Types.Objects.Strider>() : obj.AddComponent<GPhys.Abstracts.GNPC>();
            };
            io.Bind(bsp, geometry);
            io.StartMap();
            Physics.SyncTransforms();
            float u = SourceBsp.Units;
            int flyers = 0, orders = 0, cannons = 0;
            foreach (var maker in io.Actors.Where(actor => actor.Entity.Kind == "npc_template_maker").ToArray())
            {
                string kind = bsp.Entities.FirstOrDefault(entity => entity.Keys.Get("targetname").Length > 0 &&
                    entity.Keys.Get("targetname").Equals(maker.Entity.Keys.Get("TemplateName"), StringComparison.OrdinalIgnoreCase))?.Kind ?? "";
                if (kind is not ("npc_combinegunship" or "npc_combinedropship")) continue;
                string label = $"{file} {maker.Entity.Keys.Get("targetname")}";
                var old = new HashSet<SourceEntityIO.Actor>(io.Actors);
                io.Input(maker, "Spawn", "", player);
                var flyer = io.Actors.FirstOrDefault(actor => !old.Contains(actor) && actor.Entity.Kind == kind);
                Require(flyer?.Npc, label + " spawned nothing.");
                await Awaitable.WaitForSecondsAsync(.3f);
                Require(flyer.Path is { Active: true } path && path.Destination, label + " never got its flight order.");
                var goal = flyer.Path.Destination.transform;
                int ticks = 0;
                for (; ticks < 900 && !flyer.Path.Waiting && !flyer.Removed; ticks++)
                {
                    float speed = flyer.Path.Speed > 0 ? flyer.Path.Speed : 500f * u;
                    flyer.Npc.transform.position = Vector3.MoveTowards(flyer.Npc.transform.position, flyer.Path.FlightTarget(speed), .1f * speed);
                    flyer.Npc.PathMotor.Step();
                }
                await Awaitable.WaitForSecondsAsync(.2f);
                Require(flyer.Removed, $"{label} never flew off at {goal.name}, ticks {ticks}.");
                flyers++;
            }

            var sent = new HashSet<(string, string)>();
            foreach (var sender in io.Actors.ToArray())
                foreach (var order in sender.Outputs)
                {
                    string input = order.Input.ToLowerInvariant();
                    if (input == "setcannontarget") { Require(io.Find(order.Parameter) != null, $"{file} has no cannon target {order.Parameter}."); cannons++; }
                    if (input == "settargetpath") sent.Add((order.Target.ToLowerInvariant(), order.Parameter.ToLowerInvariant()));
                }
            foreach (var name in sent.Select(order => order.Item1).Distinct().OrderBy(name => name))
            {
                var template = bsp.Entities.First(entity => entity.Keys.Get("targetname").Equals(name, StringComparison.OrdinalIgnoreCase));
                var maker = io.Actors.FirstOrDefault(actor => actor.Entity.Kind == "npc_template_maker" &&
                    actor.Entity.Keys.Get("TemplateName").Equals(name, StringComparison.OrdinalIgnoreCase));
                var strider = io.Find(name);
                if (strider?.Npc == null)
                {
                    var old = new HashSet<SourceEntityIO.Actor>(io.Actors);
                    if (maker != null) io.Input(maker, "Spawn", "", player);
                    else
                        foreach (var point in io.Actors.Where(actor => actor.Entity.Kind == "point_template").ToArray())
                            if (Enumerable.Range(1, 16).Any(i => point.Entity.Keys.Get($"Template{i:00}").Equals(name, StringComparison.OrdinalIgnoreCase)))
                                io.Input(point, "ForceSpawn", "", player);
                    strider = io.Actors.FirstOrDefault(actor => !old.Contains(actor) && actor.Entity.Kind == "npc_strider");
                }
                Require(strider?.Npc, $"{file} could not spawn {name}.");
                await Awaitable.WaitForSecondsAsync(.3f);
                var body = strider.Npc.transform;
                float clock = 0f;
                foreach (var (_, target) in sent.Where(order => order.Item1 == name).OrderBy(order => order.Item2))
                {
                    io.Input(strider, "SetTargetPath", target, player);
                    Require(strider.Path is { Active: true }, $"{file} {name} dropped the order to {target}.");
                    float limit = clock + 1200f;
                    // one lap is enough for the paths that loop.
                    var seen = new HashSet<Transform>();
                    while (strider.Path.Active && clock < limit)
                    {
                        var node = strider.Path.Node;
                        Vector3 was = body.position;
                        strider.Path.StepStrider(1.8f, node.position.y, .1f);
                        Require(Vector3.Distance(was, body.position) < .4f, $"{file} {name} jumped.");
                        if (Physics.Linecast(was, body.position, out var wall, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                            !wall.collider.attachedRigidbody && !wall.transform.IsChildOf(body) && SourceCollision.Navigation(wall.collider))
                            throw new Exception($"{file} {name} walked into {wall.collider.name} at {body.position / u} on the way to {target}.");
                        clock += .1f;
                        strider.Path.Advance(clock);
                        if (strider.Path.Node != node && !seen.Add(node)) break;
                    }
                    Require(clock < limit, $"{file} {name} never got to {target}, stuck at {body.position / u}.");
                    orders++;
                }
                io.Input(strider, "ClearTargetPath", "", player);
                var rest = body.position;
                for (int i = 0; i < 10; i++) strider.Path.StepStrider(1.8f, rest.y, .1f);
                Require(!strider.Path.Moving && Vector3.Distance(rest, body.position) < .001f, $"{file} {name} kept walking without a path.");
            }
            Require(flyers == (file == "d3_c17_10b" ? 1 : 3) && (file == "d3_c17_10b" || orders >= 8 && cannons >= 10),
                $"{file} only had {flyers} flights, {orders} walks and {cannons} cannon targets.");
            story.Add($"{file} {flyers} flights, {orders} strider orders, {cannons} cannon targets");
        }
        Debug.Log("Source finale fights verified: " + string.Join("; ", story) + ".");
    }

    private static async Awaitable VerifyFireOnceRelay(GameObject player)
    {
        using var lab = new EntityLab(player, "fire once fixture");
        var relay = lab.Add("logic_relay", "'targetname' 'once' 'spawnflags' '1' 'OnTrigger' 'mail,Add,1,.1,-1'");
        var mail = lab.Add("math_counter", "'targetname' 'mail'");
        lab.Io.StartMap();
        lab.Send(relay, "Trigger");
        Require(relay.Removed && mail.Value == 0, "A fire once relay did not remove itself.");
        await Awaitable.WaitForSecondsAsync(.25f);
        Require(mail.Value == 1, "A fire once relay took its delayed outputs to the grave.");
        Debug.Log("Source fire once relays verified: delayed outputs still arrive after the relay is gone.");
    }

    // sound.cpp's ambient_generic and snd_dma.cpp's music rules, with the songs on this pc.
    // four nodes around a wall. he has to walk around it, not through it and not over it.
    private static async Awaitable VerifyNodeWalking(GameObject player)
    {
        const float unit = SourceBsp.Units;
        Vector3 origin = new Vector3(900, 400, 900);
        var root = new GameObject("node walk room");
        var npcObject = new GameObject("node walker");
        try
        {
            GameObject Box(string name, Vector3 center, Vector3 size)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = name;
                box.transform.SetParent(root.transform, false);
                box.transform.position = origin + center * unit;
                box.transform.localScale = size * unit;
                return box;
            }
            Box("floor", new Vector3(0, -8, 0), new Vector3(1000, 16, 1000));
            Box("wall", new Vector3(0, 60, 0), new Vector3(16, 120, 400));
            var spots = new[] { new Vector3(-150, 0, 0), new Vector3(-150, 0, 280), new Vector3(150, 0, 280), new Vector3(150, 0, 0) };
            using var stream = new System.IO.MemoryStream();
            using var writer = new System.IO.BinaryWriter(stream);
            writer.Write(37); writer.Write(0); writer.Write(spots.Length);
            foreach (var spot in spots)
            {
                Vector3 at = origin / unit + spot;
                writer.Write(at.x); writer.Write(at.z); writer.Write(at.y); writer.Write(0f);
                for (int hull = 0; hull < 10; hull++) writer.Write(0f);
                writer.Write((byte)2); writer.Write((short)0); writer.Write((short)0);
            }
            writer.Write(spots.Length - 1);
            for (int i = 1; i < spots.Length; i++)
            {
                writer.Write((short)(i - 1)); writer.Write((short)i);
                for (int hull = 0; hull < 10; hull++) writer.Write((byte)1);
            }
            var map = root.AddComponent<SourceNodeWalk>();
            map.Bind(stream.ToArray());
            Require(map.Graph != null && map.Graph.Nodes == 4 && map.Graph.Links == 3, "The .ain bytes didn't come back as a graph.");
            Physics.SyncTransforms();
            await Awaitable.NextFrameAsync();

            var npc = npcObject.AddComponent<GNPC>();
            npcObject.transform.position = origin + new Vector3(-140, 0, 10) * unit;
            var legs = new SourceNodeWalker(npc, map, 13 * unit, 72 * unit) { Speed = 120 * unit };
            Vector3 beside = origin + new Vector3(-140, 0, 120) * unit, across = origin + new Vector3(140, 0, 10) * unit;
            Require(legs.Plan(beside, 1.8f, out var end), "No way to walk across an empty floor.");
            legs.Take(end, .1f);
            Require(legs.Used == SourceNodeWalker.Way.Straight, $"An empty floor should be a straight walk, not {legs.Used}.");
            legs.Stop();
            Require(legs.Plan(across, 1.8f, out end), "No way around the wall.");
            legs.Take(end, .1f);
            Require(legs.Used == SourceNodeWalker.Way.Nodes, $"Going around the wall should use valve's nodes, not {legs.Used}.");
            float walked = 0f, longest = 0f;
            for (int i = 0; i < 1500 && legs.HasPath; i++)
            {
                Vector3 before = npcObject.transform.position;
                legs.Move(.02f);
                Vector3 at = (npcObject.transform.position - origin) / unit;
                float step = Vector3.Distance(before, npcObject.transform.position);
                walked += step;
                longest = Mathf.Max(longest, step);
                Require(!(Mathf.Abs(at.x) < 8 && Mathf.Abs(at.z) < 200), "He walked through the wall.");
                Require(Mathf.Abs(at.y) < 3, $"His feet are {at.y:0.0} units off the floor.");
            }
            Require(Vector3.Distance(npcObject.transform.position, across) < .15f, "He never made it around the wall.");
            Require(longest <= 120 * unit * .02f + .001f, $"He hopped {longest / unit:0.0} units in one step.");
            npcObject.transform.position += Vector3.up * .5f;
            for (int i = 0; i < 100; i++) legs.Settle(.02f);
            Require(Mathf.Abs(npcObject.transform.position.y - origin.y) < .01f, "He's floating.");
            Debug.Log($"Node walking: {walked / unit:0} units around a 400 unit wall, straight line when it's clear.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(npcObject);
        }
    }

    private static async Awaitable VerifyMusic(GameObject player)
    {
        var maps = SteamSourceMaps.Discover();
        SourceGeometry hl2 = null;
        int asked = 0;
        long heaviest = 0, bytes = 0;
        var songs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (string game in new[] { "hl2", "episodic", "ep2" })
            {
                var mine = maps.Where(entry => entry.IsAvailable() && System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(entry.Path))) == game &&
                    new System.IO.FileInfo(entry.Path).Length > 1000).OrderBy(entry => new System.IO.FileInfo(entry.Path).Length).ToArray();
                Require(mine.Length > 0, $"No {game} maps on this pc.");
                var geometry = new SourceGeometry(mine[0].Read(), mine[0].Mounts, UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(GoldSrcGeometry.GraphPath),
                    UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/SourceSurface.shader"), UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/SourceSkybox.shader"));
                if (game == "hl2") hl2 = geometry;
                try
                {
                    foreach (var map in mine)
                    {
                        // just the entity lump, reading a hundred whole maps takes all day.
                        using var file = System.IO.File.OpenRead(map.Path);
                        using var reader = new System.IO.BinaryReader(file);
                        file.Position = 8;
                        int at = reader.ReadInt32(), size = reader.ReadInt32();
                        file.Position = at;
                        string lump = System.Text.Encoding.GetEncoding(28591).GetString(reader.ReadBytes(size));
                        foreach (System.Text.RegularExpressions.Match block in System.Text.RegularExpressions.Regex.Matches(lump, @"\{[^{}]*""ambient_generic""[^{}]*\}"))
                        {
                            string message = System.Text.RegularExpressions.Regex.Match(block.Value, @"""message"" ""([^""]*)""", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Groups[1].Value;
                            var script = geometry.SoundScript(message);
                            string wave = script?.Waves[0] ?? message;
                            if (!wave.Contains("music/", StringComparison.OrdinalIgnoreCase)) continue;
                            asked++;
                            var clip = geometry.LoadSound(message);
                            Require(clip && clip.length > .5f && clip.channels > 0, $"{System.IO.Path.GetFileName(map.Path)} wants {message}, which is {wave}, and got nothing.");
                            Require(!wave.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) || !SourceGeometry.Loops(clip), $"{wave} loops.");
                            if (!songs.Add(wave)) continue;
                            long heavy = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(clip);
                            bytes += heavy;
                            heaviest = Math.Max(heaviest, heavy);
                        }
                    }
                }
                finally { if (game != "hl2") geometry.Dispose(); }
            }
            Require(System.IO.Directory.GetFiles(Application.temporaryCachePath, "gphys-song-*").Length == 0, "Songs left on the disk.");
            Debug.Log($"Source songs verified: {asked} cues in the maps, {songs.Count} different files, all of them load. {bytes >> 20} MB together, {heaviest >> 20} MB for the biggest.");

            using (var lab = new EntityLab(player, "music fixture"))
            {
                lab.Io.BindAudio(null, hl2.LoadSound, hl2.SoundScript);
                const string loopWave = "ambient/atmosphere/station_ambience_stereo_loop1.wav", plainWave = "music/stingers/industrial_suspense1.wav";
                var intro = lab.Add("ambient_generic", "'targetname' 'intro' 'message' 'Trainride.intro' 'spawnflags' '17' 'health' '10' 'radius' '1250' 'pitch' '100'");
                var once = lab.Add("ambient_generic", "'targetname' 'once' 'message' 'song3' 'spawnflags' '49' 'health' '10' 'radius' '1250' 'pitch' '100'");
                var raw = lab.Add("ambient_generic", "'targetname' 'raw' 'message' '#music/HL2_song2.mp3' 'spawnflags' '49' 'health' '8' 'radius' '1250' 'pitch' '100'");
                var loud = lab.Add("ambient_generic", "'targetname' 'loud' 'message' 'song1' 'spawnflags' '33' 'health' '10' 'radius' '1250' 'pitch' '100'");
                var hum = lab.Add("ambient_generic", $"'targetname' 'hum' 'message' '{loopWave}' 'spawnflags' '0' 'health' '5' 'radius' '1250' 'pitch' '100' 'SourceEntityName' 'spot'");
                var sting = lab.Add("ambient_generic", $"'targetname' 'sting' 'message' '{plainWave}' 'spawnflags' '0' 'health' '10' 'radius' '1250' 'pitch' '100'");
                var spot = lab.Add("info_target", "'targetname' 'spot' 'origin' '900 0 0'");
                lab.Io.StartMap();
                Require(!intro.Sound && !once.Sound && !raw.Sound, "Music started before anybody asked.");
                Require(!loud.Sound, "Sounds that don't loop never start on their own, silent flag or not.");
                Require(hum.Sound && hum.Sound.isPlaying && hum.Sound.loop && hum.Sound.spatialBlend == 1f && Mathf.Approximately(hum.Sound.volume, .5f) &&
                    Vector3.Distance(hum.Sound.transform.position, spot.Object.transform.position) < .01f, "A normal ambience isn't looping at its source.");
                Require(sting.Sound && sting.Sound.isPlaying && !sting.Sound.loop, "A wav without a cue is looping.");

                lab.Send(intro, "PlaySound");
                var song = intro.Sound;
                float written = hl2.SoundScript("Trainride.intro").Volume.x;
                Require(song && song.isPlaying && !song.loop && song.spatialBlend == 0f && song.bypassEffects && song.bypassListenerEffects && song.bypassReverbZones, "The intro song isn't flat, dry and once.");
                Require(written is > 0f and < 1f && Mathf.Abs(song.volume - Mathf.Min(1f, written * SourceSong.Mix)) < .001f, $"Script volume {written} came out as {song.volume}.");
                await Awaitable.WaitForSecondsAsync(1f);
                float reached = song.time;
                Require(reached > .3f, $"One second in and the song is at {reached}.");
                lab.Send(intro, "PlaySound");
                Require(intro.Sound == song && song.time >= reached, "Asking twice restarted the song.");
                lab.Send(intro, "Volume", "5");
                Require(Mathf.Abs(song.volume - .5f * SourceSong.Mix) < .001f, "Volume input ignored.");
                SourceGameHooks.MusicVolume = .5f;
                await Awaitable.NextFrameAsync();
                await Awaitable.NextFrameAsync();
                Require(Mathf.Abs(song.volume - .25f * SourceSong.Mix) < .001f, "The music slider does nothing.");
                SourceGameHooks.MusicVolume = 1f;
                lab.Send(intro, "FadeOut", "2");
                await Awaitable.WaitForSecondsAsync(.6f);
                Require(song.isPlaying && song.volume < .5f * SourceSong.Mix && song.volume > .1f, $"Fading, but at {song.volume}.");
                await Awaitable.WaitForSecondsAsync(1.6f);
                Require(!song.isPlaying, "FadeOut never got there.");
                lab.Send(intro, "StopSound");
                lab.Send(intro, "PlaySound");
                Require(song.isPlaying && song.time < .2f && Mathf.Abs(song.volume - Mathf.Min(1f, written * SourceSong.Mix)) < .001f, "It doesn't start over after a fade.");
                lab.Send(intro, "ToggleSound");
                Require(!song.isPlaying, "ToggleSound left it on.");

                lab.Send(raw, "PlaySound");
                Require(raw.Sound && Mathf.Abs(raw.Sound.volume - .8f * SourceSong.Mix) < .001f, "A bare mp3 doesn't use the entity's volume.");
                lab.Send(once, "PlaySound");
                await Awaitable.WaitForSecondsAsync(.5f);
                var tune = once.Sound;
                lab.Send(once, "Kill");
                await Awaitable.NextFrameAsync();
                await Awaitable.NextFrameAsync();
                Require(tune && tune.isPlaying, "Killing the entity killed the song.");
                lab.Send(hum, "Kill");
                await Awaitable.NextFrameAsync();
                await Awaitable.NextFrameAsync();
                Require(!spot.Object.GetComponentInChildren<AudioSource>(), "A killed ambience is still humming.");

                // and now a level change with two songs on.
                var travelling = lab.Io.PlayingSongs();
                Require(travelling.Count == 2 && travelling.All(item => item.Time > .2f), $"{travelling.Count} songs packed for the trip.");
                using var there = new EntityLab(player, "music fixture, next map");
                there.Io.BindAudio(null, hl2.LoadSound, hl2.SoundScript);
                var same = there.Add("ambient_generic", "'targetname' 'same' 'message' 'song3' 'spawnflags' '49' 'health' '10' 'radius' '1250' 'pitch' '100'");
                there.Io.RestartSongs(travelling);
                there.Io.StartMap();
                var carried = there.Root.GetComponentsInChildren<SourceSong>().Select(item => item.GetComponent<AudioSource>()).ToArray();
                Require(carried.Length == 2 && carried.All(item => item.isPlaying && item.time > .2f), "The songs didn't survive the level change: " + string.Join(", ", carried.Select(item => item.time)));
                there.Send(same, "PlaySound");
                await Awaitable.WaitForSecondsAsync(.3f);
                Require(there.Root.GetComponentsInChildren<SourceSong>().Length == 2 && carried.Contains(same.Sound) && same.Sound.isPlaying && same.Sound.time > .3f, "The same song is on twice, or started over.");
            }
            Debug.Log("Source music verified: scripts, volume, slider, fades, no loops, no double plays, songs that outlive their entity and level changes.");
            VerifyMicrophones(hl2, player);
        }
        finally
        {
            SourceGameHooks.MusicVolume = 1f;
            hl2?.Dispose();
        }
    }

    // ep2_outland_12's teleporters, same wiring, less waiting.
    private static async Awaitable VerifyMagnusson(GameObject player)
    {
        using var lab = new EntityLab(player, "magnusson fixture");
        SourceBuster.All.Clear();
        try
        {
            Vector3 spot = new(50000, 60000, 136);
            var trigger = lab.Box("trigger_multiple", "tele_trigger", spot, "'wait' '7' 'StartDisabled' '0' 'spawnflags' '8' " + lab.Count("OnEndTouchAll", "spinups") +
                " 'OnEndTouchAll' 'tele_trigger,Disable,,0,-1' 'OnEndTouchAll' 'tele_template,ForceSpawn,,.4,-1'");
            trigger.Object.transform.localScale *= 1.5f;
            lab.Box("weapon_striderbuster", "tele_mag", spot, "'spawnflags' '72' 'dud' '0' " + lab.Count("OnShotDown", "shot") + " " + lab.Count("OnShatter", "shattered") + " " +
                lab.Count("OnPhysGunPickup", "picked"));
            var template = lab.Add("point_template", $"'targetname' 'tele_template' 'origin' '50000 59960 104' 'Template01' 'tele_mag' 'spawnflags' '2' 'OnEntitySpawned' 'tele_trigger,Enable,,0,-1'");
            var crate = lab.Box("prop_physics", "crate", new Vector3(50400, 60000, 100));
            var beacon = lab.Add("info_radar_target", "'targetname' 'beacon' 'origin' '50400 60000 120' 'type' '1' 'radius' '1500' 'mode' '1' 'StartDisabled' '1' 'parentname' 'crate'");
            var plain = lab.Add("info_radar_target", "'targetname' 'dog' 'origin' '50800 60000 120' 'type' '2' 'radius' '-1'");
            lab.Add("game_weapon_manager", "'targetname' 'weapon_manager' 'weaponname' 'weapon_striderbuster' 'maxpieces' '5' 'ammomod' '1'");
            lab.Io.BindTemplates();
            lab.Io.StartMap();
            lab.Send(beacon, "SetParent", "crate");
            await Steps(2);
            Require(SourceBuster.All.Count == 0, "A template-only buster showed up by itself.");

            lab.Send(template, "ForceSpawn");
            await Steps(4);
            Require(SourceBuster.All.Count == 1, $"The teleporter made {SourceBuster.All.Count} busters.");
            var first = SourceBuster.All[0];
            var body = first.Object.GetComponent<Rigidbody>();
            Require(body.isKinematic && !first.Dud && first.Managed && Vector3.Distance(first.Object.transform.position, SourceBsp.World(spot)) < .01f, "The first buster isn't floating in its teleporter.");
            Require(trigger.Enabled && trigger.Contacts.Count == 1 && lab.Value("spinups") == 0, $"The teleporter doesn't feel its own buster: {trigger.Contacts.Count} touching.");

            SourceFrozenProp.Grabbed(first.Object.GetComponent<Collider>());
            SourceEntityIO.WeaponHands(body, SourceEntityIO.HandUse.Grab);
            Require(!body.isKinematic && lab.Value("picked") == 1, "A gravity gun can't get the buster off its stand.");
            body.position = first.Object.transform.position += Vector3.right * 3f;
            await Steps(4);
            Require(lab.Value("spinups") == 1 && !trigger.Enabled, "Taking the buster didn't spin the teleporter up.");
            await Awaitable.WaitForSecondsAsync(.6f);
            await Steps(4);
            Require(SourceBuster.All.Count == 2 && trigger.Enabled && trigger.Contacts.Count == 1, $"No refill: {SourceBuster.All.Count} busters, trigger {trigger.Enabled}, touching {trigger.Contacts.Count}.");

            first.Say("OnShatter");
            first.Say("OnShotDown");
            first.Burst();
            await Steps(2);
            Require(lab.Value("shattered") == 1 && lab.Value("shot") == 1, "Hunters popped a buster and the map never heard.");
            Require(lab.Io.Actors.Count(actor => !actor.Removed && !actor.TemplateOnly && actor.Entity.Kind == "weapon_striderbuster") == 1, "The dead buster is still on the books.");

            var sticky = (GPhys.Types.IRadarTrackable)beacon.Logic;
            Require(GPhys.Types.RadarSystem.Targets.Contains(sticky) && sticky.Contact == GPhys.Types.RadarContact.None, "A disabled beacon is talking.");
            lab.Send(beacon, "Enable");
            Require(sticky.Contact == GPhys.Types.RadarContact.MagnussonRdu && Mathf.Abs(sticky.Reach - 1500f * SourceBsp.Units) < .01f, $"Beacon is {sticky.Contact} with reach {sticky.Reach}.");
            sticky.Spotted();
            Require(sticky.Reach < 0f, "A sticky beacon forgot it was found.");
            Vector3 was = sticky.Position;
            crate.Object.transform.position += Vector3.up * 2f;
            Require(Mathf.Abs(sticky.Position.y - was.y - 2f) < .01f, "The beacon fell off its crate.");
            var dog = (GPhys.Types.IRadarTrackable)plain.Logic;
            Require(dog.Contact == GPhys.Types.RadarContact.Dog && dog.Reach < 0f, "Dog isn't on the radar.");
            lab.Send(plain, "Disable");
            Require(dog.Contact == GPhys.Types.RadarContact.None, "Disable left dog on the radar.");
            lab.Send(plain, "Kill");
            Require(!GPhys.Types.RadarSystem.Targets.Contains(dog), "A dead beacon is still registered.");

            for (int i = 0; i < 7; i++)
                SourceBuster.Spawn(SourceBsp.World(new Vector3(52000 + i * 64, 60000, 100)), Quaternion.identity, false, true, lab.Io, _ => { }, () => { }).Dropped = true;
            await Awaitable.WaitForSecondsAsync(2.3f);
            Require(SourceBuster.Litter().Count == 5, $"{SourceBuster.Litter().Count} busters left on the floor, the map asked for 5.");
            Debug.Log("Source magnusson devices verified: stand, trigger, refill, outputs, beacons and cleanup.");
        }
        finally
        {
            foreach (var bomb in SourceBuster.All) if (bomb.Object) UnityEngine.Object.Destroy(bomb.Object);
            SourceBuster.All.Clear();
        }
    }

    // the lamp texture is bright at the lamp. sideways it would be bright along one edge instead.
    private static async Awaitable VerifyBeamTextures(GameObject player)
    {
        var geometry = RealContent().Geometry;
        var texture = geometry.BeamVisual("sprites/glow_test02")?.GetTexture(GoldSrcGeometry.BaseMap);
        Require(texture, "The spotlight beam texture did not load.");
        var small = RenderTexture.GetTemporary(32, 32, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(texture, small);
        var before = RenderTexture.active;
        RenderTexture.active = small;
        var read = new Texture2D(32, 32, TextureFormat.RGBA32, false, true);
        read.ReadPixels(new Rect(0, 0, 32, 32), 0, 0);
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(small);
        // a line's u runs from the lamp to the end, v goes across it.
        float lamp = read.GetPixel(5, 16).g, end = read.GetPixel(29, 16).g, low = read.GetPixel(12, 1).g, high = read.GetPixel(12, 30).g;
        UnityEngine.Object.DestroyImmediate(read);
        Require(lamp > end * 3f && lamp > .3f && low < .1f && high < .1f, $"The light shaft lies sideways: lamp {lamp:0.00}, end {end:0.00}, edges {low:0.00}/{high:0.00}.");
        await Awaitable.NextFrameAsync();
        Debug.Log($"Source beam textures verified: {lamp:0.00} at the lamp, {end:0.00} at the end, dark edges.");
    }

    private static async Awaitable VerifySensors(GameObject player)
    {
        using var lab = new EntityLab(player, "sensor fixture");
        var pointer = lab.Add("info_target", "'targetname' 'pointer' 'origin' '50000 0 0' 'angles' '0 90 0'");
        lab.Add("info_target", "'targetname' 'mark' 'origin' '50100 0 0' 'angles' '0 0 0'");
        var angle = lab.Add("point_anglesensor", "'target' 'pointer' 'lookatname' 'mark' 'tolerance' '35' 'duration' '.1' " +
            lab.Count("OnFacingLookat", "facing") + " " + lab.Count("OnNotFacingLookat", "away") + " " + lab.Store("FacingPercentage", "percent"));
        var drift = lab.Box("prop_physics", "drift", new Vector3(50000, 500, 0));
        var speed = lab.Add("point_velocitysensor", "'origin' '50000 1000 0' 'axis' '50100 1000 0' 'target' 'drift' 'enabled' '1' " +
            lab.Store("Velocity", "speed"));
        var wheel = lab.Box("prop_physics", "wheel", new Vector3(50000, 2000, 0));
        wheel.Object.GetComponent<Rigidbody>().angularDamping = 0f;
        var spin = lab.Add("point_angularvelocitysensor", "'target' 'wheel' 'threshold' '-100' 'fireinterval' '.1' 'origin' '50000 3000 0' " +
            "'axis' '50000 3000 100' 'usehelper' '1' " + lab.Count("OnGreaterThan", "fast") + " " + lab.Count("OnLessThan", "slow"));
        lab.Io.StartMap();
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(lab.Value("facing") == 0 && lab.Value("percent") == 0, "Angle sensor fired while the target looked away.");
        lab.Send(angle, "Test");
        Require(lab.Value("away") == 1, "Angle sensor Test did not report a miss.");
        pointer.Object.transform.rotation = Quaternion.LookRotation(Vector3.right);
        await Awaitable.WaitForSecondsAsync(.25f);
        Require(lab.Value("facing") == 1 && lab.Value("percent") > .99f, $"Angle sensor facing fired {lab.Value("facing")} times at {lab.Value("percent")}, enabled {angle.Enabled}.");
        lab.Send(angle, "Disable");
        pointer.Object.transform.rotation = Quaternion.LookRotation(Vector3.left);
        await Awaitable.WaitForSecondsAsync(.05f);
        Require(lab.Value("percent") > .99f, "A disabled angle sensor kept measuring.");

        drift.Object.GetComponent<Rigidbody>().linearVelocity = new Vector3(3, 4, 0) * (100 * SourceBsp.Units);
        await Steps(3);
        Require(Mathf.Abs(lab.Value("speed") - 300f) < 3f, $"Velocity along the axis was {lab.Value("speed")} instead of 300.");
        lab.Send(speed, "Disable");
        drift.Object.GetComponent<Rigidbody>().linearVelocity = Vector3.zero;
        await Steps(3);
        Require(lab.Value("speed") > 290f, "Disabled velocity sensor kept reporting.");

        // counterclockwise seen from above in source is a negative turn around unity up.
        wheel.Object.GetComponent<Rigidbody>().angularVelocity = Vector3.down * (200 * Mathf.Deg2Rad);
        await Awaitable.WaitForSecondsAsync(.3f);
        Require(lab.Value("fast") == 1 && lab.Value("slow") == 0, "Spin above the threshold was not reported exactly once.");
        wheel.Object.GetComponent<Rigidbody>().angularVelocity = Vector3.zero;
        await Awaitable.WaitForSecondsAsync(.3f);
        Require(lab.Value("slow") == 1, "Stopped wheel did not fall back below the threshold.");
        lab.Send(spin, "Kill");
        Require(spin.Removed && spin.Logic == null, "Killed sensor kept its logic.");
        Debug.Log("Source sensors verified: facing cone, hold time, percentage, axis velocity, signed spin threshold, interval, inputs and removal.");
    }

    private static async Awaitable VerifySceneListsAndMarkers(GameObject player)
    {
        using var lab = new EntityLab(player, "scene list fixture");
        var first = lab.Add("logic_choreographed_scene", "'targetname' 'line_a'");
        var second = lab.Add("logic_choreographed_scene", "'targetname' 'line_b'");
        var third = lab.Add("logic_choreographed_scene", "'targetname' 'line_c'");
        var last = lab.Add("logic_choreographed_scene", "'targetname' 'line_d'");
        var inner = lab.Add("logic_scene_list_manager", "'targetname' 'inner' 'scene0' 'line_b' 'scene1' 'line_c'");
        var outer = lab.Add("logic_scene_list_manager", "'targetname' 'outer' 'scene0' 'line_a' 'scene1' 'inner' 'scene2' 'line_d'");
        // looking at a measured reference two units ahead of the source has to land two units ahead of the copy.
        lab.Add("info_target", "'targetname' 'watcher' 'origin' '50000 0 0'");
        var watched = lab.Add("info_target", "'targetname' 'base' 'origin' '50100 0 0'");
        var copy = lab.Add("info_target", "'targetname' 'copy' 'origin' '0 0 0'");
        lab.Add("info_target", "'targetname' 'copy_base' 'origin' '60000 0 0' 'angles' '0 90 0'");
        var measure = lab.Add("logic_measure_movement", "'MeasureTarget' 'watcher' 'MeasureReference' 'base' 'target' 'copy' " +
            "'TargetReference' 'copy_base' 'TargetScale' '2' 'MeasureType' '0'");
        var crash = lab.Add("info_target_gunshipcrash", "'origin' '50000 9000 500' " + lab.Count("OnCrashed", "crashes"));
        lab.Add("info_target", "'targetname' 'barrel' 'origin' '52000 5000 0'");
        var volume = new GameObject("hint volume");
        volume.transform.position = SourceBsp.World(new Vector3(52000, 5000, 0));
        volume.AddComponent<BoxCollider>().size = Vector3.one * (400 * SourceBsp.Units);
        var hint = lab.Add("info_apc_missile_hint", "'targetname' 'road' 'target' 'barrel' 'origin' '52000 5000 0'", volume);
        var flesh = lab.Add("point_flesh_effect_target", "'radius' '0'");
        lab.Io.StartMap();
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
        lab.Io.StartedScene(third);
        Require(second.Removed && first.Removed && !third.Removed && !last.Removed && !inner.Removed,
            "Starting a nested scene did not retire exactly the earlier lines.");
        lab.Send(outer, "Shutdown");
        Require(outer.Removed && inner.Removed && third.Removed && last.Removed, "Shutdown left scenes or nested lists behind.");

        Vector3 expected = SourceBsp.World(new Vector3(60000, -50, 0));
        Require(Vector3.Distance(copy.Object.transform.position, expected) < .02f &&
            Vector3.Dot(copy.Object.transform.forward, SourceBsp.Direction(Vector3.up)) > .999f,
            $"Measured movement landed at {copy.Object.transform.position} instead of {expected}.");
        lab.Send(measure, "Disable");
        watched.Object.transform.position += Vector3.up * 5f;
        await Awaitable.NextFrameAsync();
        Require(Vector3.Distance(copy.Object.transform.position, expected) < .02f, "Disabled movement copy kept moving.");

        Vector3 near = crash.Object.transform.position + Vector3.right * 4f;
        var found = SourceEntityIO.GunshipCrashTarget(near, Physics.DefaultRaycastLayers, out bool any);
        Require(found != null && any, "An open crash target was not found.");
        found.Crashed();
        Require(lab.Value("crashes") == 1, "Crash target did not fire OnCrashed.");
        var wall = new GameObject("crash wall").AddComponent<BoxCollider>();
        wall.transform.SetParent(lab.Root.transform);
        wall.transform.position = crash.Object.transform.position + Vector3.right * 2f;
        wall.size = new Vector3(.2f, 4, 4);
        Physics.SyncTransforms();
        Require(SourceEntityIO.GunshipCrashTarget(near, Physics.DefaultRaycastLayers, out any) == null && any,
            "A blocked crash target was not reported as existing.");
        lab.Send(crash, "Disable");
        SourceEntityIO.GunshipCrashTarget(near, Physics.DefaultRaycastLayers, out any);
        Require(!any, "A disabled crash target was still offered.");

        float u = SourceBsp.Units;
        Vector3 barrel = hint.Object.transform.position;
        Transform Aim(Vector3 enemy, Vector3 velocity) => SourceEntityIO.MissileHintTarget("road",
            barrel + Vector3.left * (1200 * u), Vector3.right * (1000 * u), enemy, velocity);
        Require(Aim(barrel + Vector3.right * (700 * u), Vector3.left * (400 * u)) && !Aim(barrel + Vector3.right * (700 * u), Vector3.right * (400 * u)) &&
            !Aim(barrel + Vector3.forward * (6000 * u), Vector3.back * (6000 * u)),
            "Missile hint ignored the predicted car path or the approach cone.");
        lab.Send(hint, "Kill");
        Require(!Aim(barrel + Vector3.right * (700 * u), Vector3.left * (400 * u)), "Killed missile hint still redirected rockets.");

        lab.Send(flesh, "SetRadius", "25 .2 0");
        await Awaitable.WaitForSecondsAsync(.1f);
        float middle = ((SourceEntityIO.FleshTarget)flesh.Logic).Radius;
        await Awaitable.WaitForSecondsAsync(.2f);
        Require(middle > .5f && middle < 24.5f && Mathf.Approximately(((SourceEntityIO.FleshTarget)flesh.Logic).Radius, 25f) &&
            flesh.Object.GetComponent<Light>().enabled && Shader.GetGlobalVector("_FleshEffectCenterRadius1").w > .1f,
            "Flesh effect radius did not blend or reach the renderer.");
        lab.Send(flesh, "Kill");
        Require(Shader.GetGlobalVector("_FleshEffectCenterRadius1").w == 0, "Removed flesh effect left its sphere behind.");
        Debug.Log("Source scene lists and markers verified: nested lists, shutdown, measured movement, crash targets, missile hints and flesh radius.");
    }

    private static async Awaitable VerifyConstraintAnchors(GameObject player)
    {
        using var lab = new EntityLab(player, "anchor fixture");
        var crate = lab.Box("prop_physics", "anchor_crate", new Vector3(50000, 0, 0));
        var other = lab.Box("prop_physics", "anchor_other", new Vector3(50000, 100, 0));
        var pin = lab.Add("info_constraint_anchor", "'targetname' 'pin' 'parentname' 'anchor_crate' 'massScale' '5' 'origin' '50010 0 0'");
        lab.Send(pin, "SetParent", "anchor_crate");
        var rope = lab.Add("phys_lengthconstraint", "'attach1' 'pin' 'attach2' 'anchor_other' 'origin' '50000 100 0' 'addlength' '20'");
        lab.Io.StartMap();
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
        var joint = other.Object.GetComponent<SpringJoint>();
        Require(joint && joint.connectedBody == crate.Object.GetComponent<Rigidbody>(), "Anchor name did not resolve to its parent body.");
        Require(Mathf.Approximately(joint.connectedMassScale, .2f) && Mathf.Approximately(joint.massScale, 1f), "Anchor mass scale was lost.");
        Require(Vector3.Distance(crate.Object.transform.TransformPoint(joint.connectedAnchor), pin.Object.transform.position) < .01f &&
            rope.Constraint.TotalLength > 100 * SourceBsp.Units, "Rope ignored the authored anchor position.");
        Debug.Log("Source constraint anchors verified: parent body lookup, authored position and mass scale.");
    }

    private static readonly Dictionary<string, (SourceBsp Bsp, SourceGeometry Geometry)> realContent = new();

    // the credits map is a tiny room with every hl2 model mounted behind it. perfect.
    private static (SourceBsp Bsp, SourceGeometry Geometry) RealContent(string game = "d1_canals_01.bsp")
    {
        if (realContent.TryGetValue(game, out var ready)) return ready;
        var maps = SteamSourceMaps.Discover();
        var map = maps.First(entry => System.IO.Path.GetFileName(entry.Path) == game);
        var home = maps.First(entry => System.IO.Path.GetFileName(entry.Path) == "d1_canals_01.bsp");
        var bsp = SourceBsp.Read(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(home.Path), "credits.bsp"));
        var geometry = new SourceGeometry(bsp, map.Mounts, UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(GoldSrcGeometry.GraphPath),
            UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(SourceHdr.SurfaceAssetPath), UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(SourceHdr.SkyAssetPath));
        return realContent[game] = (bsp, geometry);
    }

    private static async Awaitable VerifyRigs(GameObject player)
    {
        var geometry = RealContent().Geometry;
        const string gun = "models/props_combine/bunker_gun01.mdl";
        var baked = geometry.SpawnModel(gun, 0, Vector3.up * 3000f, Quaternion.Euler(0, 30, 0));
        var live = geometry.SpawnModel(gun, 0, Vector3.up * 3000f, Quaternion.Euler(0, 30, 0));
        Require(baked && live, "Bunker gun model did not load.");
        var rig = geometry.Rig(live, gun, 0);
        Require(rig && rig.Attachment("muzzle") && rig.Attachment("aimrotation"), "Bunker gun rig lost its attachments.");
        rig.SetPose("aim_yaw", 0f);
        rig.SetPose("aim_pitch", 0f);
        rig.Pose();
        Vector3 rest = rig.Attachment("muzzle").position;
        var skin = live.GetComponent<SkinnedMeshRenderer>();
        var posed = new Mesh();
        skin.BakeMesh(posed, true);
        Bounds a = baked.GetComponent<MeshFilter>().sharedMesh.bounds, b = posed.bounds;
        Require(Vector3.Distance(a.center, b.center) < .12f && Vector3.Distance(a.size, b.size) < .25f,
            $"Rigged gun rests at {b} while the baked one sits at {a}.");
        Vector3 front = rig.Attachment("muzzle").right;
        float Yaw() => Vector3.SignedAngle(Vector3.ProjectOnPlane(front, Vector3.up),
            Vector3.ProjectOnPlane(rig.Attachment("muzzle").right, Vector3.up), Vector3.up);
        rig.SetPose("aim_yaw", 40f);
        rig.Pose();
        float left = Yaw();
        rig.SetPose("aim_yaw", -40f);
        rig.Pose();
        float right = Yaw();
        rig.SetPose("aim_yaw", 0f);
        rig.SetPose("aim_pitch", 30f);
        rig.Pose();
        float drop = rest.y - rig.Attachment("muzzle").position.y;
        Require(Mathf.Abs(left + 40f) < 1.5f && Mathf.Abs(right - 40f) < 1.5f && drop > .1f,
            $"Bunker gun pose parameters turned {left} and {right} degrees and dropped the muzzle {drop} m.");
        UnityEngine.Object.DestroyImmediate(baked);
        UnityEngine.Object.DestroyImmediate(live);
        await Awaitable.NextFrameAsync();
        Debug.Log($"Source model rigs verified: bunker gun rest pose, attachments, yaw {left:0.0}/{right:0.0} and pitch.");
    }

    private static SourceEntityIO.Tank Gun(SourceEntityIO.Actor actor) => (SourceEntityIO.Tank)actor.Logic;

    private static async Awaitable VerifyTanks(GameObject player)
    {
        using var lab = new EntityLab(player, "tank fixture");
        float u = SourceBsp.Units;
        var shots = SourceGameHooks.Bullets;
        shots.Clear();
        const string stats = "'yawrate' '200' 'yawrange' '60' 'yawtolerance' '15' 'pitchrate' '120' 'pitchrange' '45' 'pitchtolerance' '15' " +
            "'firerate' '10' 'persistence' '1' 'maxRange' '2000' 'bullet' '3' 'bullet_damage' '26' 'bullet_damage_vs_player' '5' 'barrel' '31' ";
        SourceEntityIO.Actor MakeGun(string name, Vector3 origin, string keys)
        {
            var actor = lab.Box("func_tank", name, origin, stats + keys);
            UnityEngine.Object.DestroyImmediate(actor.Object.GetComponent<Rigidbody>());
            return actor;
        }
        lab.Box("func_brush", "bait", new Vector3(50600, 300, 0));
        var auto = MakeGun("auto", new Vector3(50000, 0, 0), "'spawnflags' '17' " + lab.Count("OnFire", "fired") + " " +
            lab.Count("OnAquireTarget", "acquired") + " " + lab.Count("OnLoseTarget", "lost") + " " + lab.Count("OnReadyToFire", "readied"));

        var volumeBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
        volumeBox.transform.position = SourceBsp.World(new Vector3(49900, 4000, 0));
        volumeBox.transform.localScale = Vector3.one * 2f;
        lab.Add("trigger_multiple", "'targetname' 'seat' 'model' '*1' 'origin' '49900 4000 0' 'spawnflags' '1'", volumeBox);
        var mounted = MakeGun("mounted", new Vector3(50000, 4000, 0), "'spawnflags' '32' 'control_volume' 'seat' 'ammo_count' '5' " +
            lab.Count("OnGotPlayerController", "manned") + " " + lab.Count("OnLostPlayerController", "left") + " " + lab.Count("OnAmmoDepleted", "dry"));

        lab.Io.CreateNpc = entity =>
        {
            var obj = new GameObject("Fixture " + entity.Kind);
            obj.transform.SetParent(lab.Root.transform);
            obj.transform.position = SourceBsp.World(entity.Origin);
            obj.AddComponent<CapsuleCollider>();
            return obj.AddComponent<GNPC>();
        };
        lab.Add("info_target", "'targetname' 'standhere' 'origin' '49960 8000 -20'");
        var crewed = MakeGun("crewed", new Vector3(50000, 8000, 0), "'spawnflags' '1056' 'control_volume' 'seat' 'npc_man_point' 'standhere' " +
            lab.Count("OnGotController", "gunner") + " " + lab.Count("OnLostController", "gunnerless") + " " + lab.Count("OnFire", "crewfire"));
        var soldier = lab.Add("npc_combine_s", "'targetname' 'gunner' 'origin' '49960 8000 -20'");
        var rebel = lab.Add("npc_citizen", "'targetname' 'victim' 'origin' '50700 8100 0'");
        lab.Io.StartMap();
        if (!soldier.Npc) lab.Send(soldier, "Spawn");
        if (!rebel.Npc) lab.Send(rebel, "Spawn");
        Require(soldier.Npc && rebel.Npc, "Tank fixture npcs did not spawn.");
        Physics.SyncTransforms();

        lab.Send(auto, "SetTargetEntityName", "bait");
        await Awaitable.WaitForSecondsAsync(2.4f);
        Vector3 aim = (SourceBsp.World(new Vector3(50600, 300, 0)) - Gun(auto).Barrel).normalized;
        Require(Vector3.Dot(Gun(auto).Forward, aim) > .999f && lab.Value("acquired") == 1 && lab.Value("readied") >= 1,
            $"Active tank points {Vector3.Angle(Gun(auto).Forward, aim)} degrees off after acquiring {lab.Value("acquired")} times.");
        Require(Gun(auto).Yaw > 20f && Gun(auto).Yaw < 35f, $"Tank yaw reads {Gun(auto).Yaw} source degrees for a target on its left.");
        int auto1 = shots.Count(shot => shot.Shooter == auto.Object.transform);
        Require(lab.Value("fired") >= 3 && auto1 >= 6 && shots.TrueForAll(shot => shot.Damage == 26f && shot.PlayerDamage == 5f),
            $"Active tank fired {lab.Value("fired")} bursts and {auto1} bullets.");
        var wall = new GameObject("tank wall").AddComponent<BoxCollider>();
        wall.transform.SetParent(lab.Root.transform);
        wall.transform.position = SourceBsp.World(new Vector3(50300, 150, 0));
        wall.size = new Vector3(.3f, 4f, 6f);
        Physics.SyncTransforms();
        await Awaitable.WaitForSecondsAsync(.3f);
        float before = lab.Value("fired");
        await Awaitable.WaitForSecondsAsync(.5f);
        Require(lab.Value("fired") == before && lab.Value("lost") >= 1, "Tank shot straight through a wall.");
        UnityEngine.Object.DestroyImmediate(wall.gameObject);
        lab.Send(auto, "SetTargetPosition", "50000 1000 0");
        await Awaitable.WaitForSecondsAsync(.6f);
        Require(Mathf.Abs(Gun(auto).Yaw - 60f) < .5f, $"Tank swung to {Gun(auto).Yaw} past its 60 degree range.");
        lab.Send(auto, "Deactivate");
        await Awaitable.NextFrameAsync();
        before = lab.Value("fired");
        await Awaitable.WaitForSecondsAsync(.3f);
        Require(lab.Value("fired") == before && !Gun(auto).IsActive, "Deactivated tank kept firing.");

        // the npc gunner: walks over, takes the gun, shoots the rebel and lets go when told to.
        Require(lab.Value("gunner") == 1 && Gun(crewed).NpcController == soldier && lab.Value("crewfire") >= 3,
            $"Soldier took the gun {lab.Value("gunner")} times and fired {lab.Value("crewfire")}.");
        Require(Vector3.Dot(Gun(crewed).Forward, (rebel.Npc.WorldSpaceCenter() - Gun(crewed).Barrel).normalized) > .99f,
            "Crewed gun did not track the rebel.");
        lab.Send(crewed, "StopFindingNPCs");
        lab.Send(crewed, "ForceNPCOff");
        before = lab.Value("crewfire");
        await Awaitable.WaitForSecondsAsync(.4f);
        Require(lab.Value("gunnerless") == 1 && Gun(crewed).NpcController == null && lab.Value("crewfire") == before,
            "ForceNPCOff left somebody on the gun.");

        var body = player.GetComponent<CapsuleCollider>();
        lab.Send(mounted, "Use");
        Require(!Gun(mounted).PlayerManned, "Player used a tank from outside its control volume.");
        player.transform.position = volumeBox.transform.position;
        var eye = new GameObject("Fixture eye") { tag = "MainCamera" };
        eye.AddComponent<Camera>();
        eye.transform.SetParent(lab.Root.transform);
        eye.transform.position = volumeBox.transform.position + Vector3.up;
        eye.transform.rotation = Quaternion.LookRotation(SourceBsp.World(new Vector3(51000, 4300, 100)) - eye.transform.position);
        Physics.SyncTransforms();
        lab.Io.PollPlayer(body);
        lab.Send(mounted, "Use");
        Require(Gun(mounted).PlayerManned && lab.Value("manned") == 1, "Player could not take the tank inside its control volume.");
        await Awaitable.WaitForSecondsAsync(.5f);
        int idle = shots.Count(shot => shot.Shooter == player.transform);
        Require(idle == 0 && Gun(mounted).Yaw > 5f && Gun(mounted).Pitch < -1f, $"Player aim gave yaw {Gun(mounted).Yaw}, pitch {Gun(mounted).Pitch}, {idle} stray shots.");
        SourceGameHooks.AttackHeld = true;
        await Awaitable.WaitForSecondsAsync(1.2f);
        SourceGameHooks.AttackHeld = false;
        int spent = shots.Count(shot => shot.Shooter == player.transform);
        Require(spent == 5 && lab.Value("dry") == 1 && lab.Value("left") == 1 && !Gun(mounted).Controllable,
            $"Five round tank fired {spent} rounds and released {lab.Value("left")} times.");
        player.transform.position = Vector3.up * 2000f;
        Physics.SyncTransforms();
        lab.Io.PollPlayer(body);
        Debug.Log("Source tanks verified: tracking, range clamp, line of sight, npc gunner, player control volume, ammo and damage split.");
    }

    private static async Awaitable VerifySpecialTanks(GameObject player)
    {
        using var lab = new EntityLab(player, "special tank fixture");
        const string stats = "'yawrate' '300' 'yawrange' '180' 'yawtolerance' '15' 'pitchrate' '300' 'pitchrange' '80' 'pitchtolerance' '15' 'persistence' '1' ";
        var victimBox = lab.Box("prop_physics", "victim", new Vector3(50400, 0, 0), "'health' '60' " + lab.Count("OnBreak", "rocketed"));
        victimBox.Object.GetComponent<Rigidbody>().isKinematic = true;
        SourceEntityIO.Actor MakeGun(string kind, string name, Vector3 origin, string keys)
        {
            var actor = lab.Box(kind, name, origin, stats + keys);
            UnityEngine.Object.DestroyImmediate(actor.Object.GetComponent<Rigidbody>());
            return actor;
        }
        var rockets = MakeGun("func_tankrocket", "rockets", new Vector3(50000, 0, 0), "'spawnflags' '1' 'firerate' '.7' 'rocketspeed' '900' 'barrel' '40' " +
            "'bullet_damage_vs_player' '100' " + lab.Count("OnFire", "launched"));
        lab.Box("func_brush", "town", new Vector3(50800, 4000, -40)).Object.transform.localScale = new Vector3(8f, .3f, 8f);
        var crate = lab.Box("prop_physics", "town_crate", new Vector3(50800, 4000, 0), "'health' '20' " + lab.Count("OnBreak", "shelled"));
        crate.Object.GetComponent<Rigidbody>().isKinematic = true;
        var mortar = MakeGun("func_tankmortar", "mortar", new Vector3(50000, 4000, 0), "'firerate' '.2' 'firedelay' '.8' 'warningtime' '.4' 'barrel' '40' " +
            lab.Count("OnFire", "lobbed"));
        var mark = lab.Box("func_brush", "mark", new Vector3(50900, 8000, 0));
        var cannon = MakeGun("func_tank_combine_cannon", "cannon", new Vector3(50000, 8000, 0), "'spawnflags' '1' 'firerate' '9' 'barrel' '40' 'ammotype' 'AR2' " +
            "'maxRange' '2072' " + lab.Count("OnFire", "zapped"));
        lab.Io.StartMap();
        Physics.SyncTransforms();
        SourceGameHooks.Shakes = 0;
        lab.Send(rockets, "SetTargetEntityName", "victim");
        lab.Send(mortar, "SetTargetEntityName", "town_crate");
        lab.Send(mortar, "ShootGun");
        Require(lab.Value("lobbed") == 1 && lab.Value("shelled") == 0, "Mortar ShootGun did not fire or landed instantly.");
        await Awaitable.WaitForSecondsAsync(1.1f);
        Require(lab.Value("shelled") == 1 && SourceGameHooks.Shakes == 1, $"Mortar shell broke {lab.Value("shelled")} crates and shook {SourceGameHooks.Shakes} times.");
        var sweeping = (SourceEntityIO.Tank)cannon.Logic;
        Require(lab.Value("zapped") == 0 && cannon.Object.scene.IsValid() &&
            lab.Root.GetComponentsInChildren<LineRenderer>().Any(line => Vector3.Distance(line.GetPosition(0), sweeping.Barrel) < .1f),
            "Combine cannon has no idle beam or fired at nothing.");
        lab.Send(cannon, "SetTargetEntityName", "mark");
        await Awaitable.WaitForSecondsAsync(3.2f);
        Require(lab.Value("zapped") >= 2 && lab.Value("zapped") <= 4, $"Combine cannon fired {lab.Value("zapped")} times in 3.2 seconds.");
        await Awaitable.WaitForSecondsAsync(1f);
        Require(lab.Value("launched") >= 1 && lab.Value("rocketed") == 1, $"Rocket tank launched {lab.Value("launched")} and broke {lab.Value("rocketed")} props.");
        lab.Send(cannon, "Kill");
        lab.Send(mark, "Kill");
        await Awaitable.WaitForSecondsAsync(.3f);
        Require(lab.Root.GetComponentsInChildren<LineRenderer>().Length <= 4, "Killed combine cannon left its beam on.");
        Debug.Log("Source special tanks verified: rocket flight and blast, mortar delay and shake, cannon sweep, cadence and beam.");
    }

    private static void NpcFactory(EntityLab lab) => lab.Io.CreateNpc = entity =>
    {
        var obj = new GameObject("Fixture " + entity.Kind);
        obj.transform.SetParent(lab.Root.transform);
        obj.transform.position = SourceBsp.World(entity.Origin);
        var hull = obj.AddComponent<CapsuleCollider>();
        hull.center = Vector3.up * .5f;
        hull.height = 1.2f;
        return obj.AddComponent<GNPC>();
    };

    private static async Awaitable VerifySniper(GameObject player)
    {
        using var lab = new EntityLab(player, "sniper fixture");
        NpcFactory(lab);
        var shots = SourceGameHooks.Bullets;
        shots.Clear();
        SourceEntityIO.Sniper Brain(SourceEntityIO.Actor actor) => (SourceEntityIO.Sniper)actor.Logic;
        int ShotsOf(SourceEntityIO.Actor actor) => shots.Count(shot => shot.Shooter == actor.Object.transform);
        const string nest = "'spawnflags' '65536' 'PaintInterval' '.4' 'PaintIntervalVariance' '0' ";

        // one that hunts, one that sits there with the safety on, one that sweeps points, one that gets a grenade.
        var hunter = lab.Add("npc_sniper", "'targetname' 'hunter' 'origin' '50000 0 80' " + nest + lab.Count("OnShotFired", "shot"));
        var off = lab.Add("npc_sniper", "'targetname' 'off' 'origin' '50000 4000 80' 'spawnflags' '589824' 'PaintInterval' '.4' 'PaintIntervalVariance' '0' " +
            lab.Count("OnShotFired", "offshot"));
        var sweeper = lab.Add("npc_sniper", "'targetname' 'sweeper' 'origin' '50000 8000 80' " + nest + lab.Count("OnShotFired", "sweepshot"));
        lab.Add("info_snipertarget", "'targetname' 'first' 'target' 'second' 'speed' '.3' 'origin' '50800 8000 80'");
        lab.Add("info_snipertarget", "'targetname' 'second' 'speed' '.3' 'spawnflags' '1' 'origin' '50800 8200 80'");
        lab.Box("func_brush", "board", new Vector3(50840, 8210, 80));
        var victim = lab.Add("proto_sniper", "'targetname' 'victim' 'origin' '50000 12000 80' 'spawnflags' '65536' " + lab.Count("OnDeath", "dead"));
        var quiet = lab.Add("npc_sniper", "'targetname' 'quiet' 'origin' '50000 16000 80' 'spawnflags' '327680' " + lab.Count("OnDeath", "dead"));
        var rebel = lab.Add("npc_citizen", "'targetname' 'mark' 'origin' '50600 0 40'");
        var other = lab.Add("npc_citizen", "'targetname' 'mark2' 'origin' '50400 4000 40'");
        lab.Io.StartMap();
        foreach (var npc in new[] { rebel, other }) if (!npc.Npc) lab.Send(npc, "Spawn");
        var wall = new GameObject("sniper wall").AddComponent<BoxCollider>();
        wall.transform.SetParent(lab.Root.transform);
        wall.transform.position = SourceBsp.World(new Vector3(50500, 0, 80));
        wall.size = new Vector3(.3f, 5f, 5f);
        Physics.SyncTransforms();
        await Awaitable.WaitForSecondsAsync(.7f);
        Require(ShotsOf(hunter) == 0 && !Brain(hunter).Aiming && lab.Value("shot") == 0,
            $"Sniper shot {lab.Value("shot")} times at {Brain(hunter).CurrentEnemy} through a wall, cursor {Brain(hunter).Cursor}, at {hunter.Object.transform.position}, facing {Brain(hunter).Facing}.");
        UnityEngine.Object.DestroyImmediate(wall.gameObject);
        Physics.SyncTransforms();
        float seen = Time.time, first = 0f;
        bool painted = false;
        while (Time.time - seen < 2f && first == 0f)
        {
            await Awaitable.NextFrameAsync();
            painted |= Brain(hunter).Aiming;
            if (lab.Value("shot") > 0) first = Time.time - seen;
        }
        Require(painted && first > .35f && first < 1f, $"Sniper painted {painted} and fired after {first} s with a .4 s paint interval.");
        await Awaitable.WaitForSecondsAsync(.4f);
        var hit = shots.First(shot => shot.Shooter == hunter.Object.transform);
        Require(hit.Damage == 100f && hit.PlayerDamage == 20f && Vector3.Dot(hit.Direction, Vector3.right) > .99f,
            $"Sniper bullet did {hit.Damage}/{hit.PlayerDamage} going {hit.Direction}.");
        Require(lab.Value("offshot") == 0, "A sniper that starts off fired anyway.");
        rebel.Npc.KillFixture();
        lab.Send(off, "EnableSniper");
        await Awaitable.WaitForSecondsAsync(1.2f);
        Require(lab.Value("offshot") >= 1, "EnableSniper did not wake the sniper.");
        lab.Send(off, "DisableSniper");
        await Awaitable.NextFrameAsync();
        float before = lab.Value("offshot");
        await Awaitable.WaitForSecondsAsync(1.8f);
        Require(lab.Value("offshot") == before, "Disabled sniper kept shooting.");

        lab.Send(sweeper, "SweepTarget", "first");
        await Awaitable.WaitForSecondsAsync(.2f);
        Require(Brain(sweeper).Aiming && lab.Value("sweepshot") == 0, "Sweeping sniper has no laser out.");
        await Awaitable.WaitForSecondsAsync(1f);
        var sweepLine = (SourceBsp.World(new Vector3(50800, 8200, 80)) - sweeper.Object.transform.position).normalized;
        Require(lab.Value("sweepshot") == 1 && shots.Exists(shot => shot.Shooter == sweeper.Object.transform && Vector3.Dot(shot.Direction, sweepLine) > .9999f),
            $"Sweep fired {lab.Value("sweepshot")} times at the shoot-me target.");

        // bullets bounce off its ego, a bang on the doorstep doesn't.
        int corpses = SourceGameHooks.Corpses;
        Require(!victim.Logic.Hurt(500f, SourceEntityIO.Hit.Bullet, victim.Object.transform.position, player), "A bullet hurt the sniper.");
        SourceEntityIO.WeaponBlast(victim.Object.transform.position + Vector3.right * 6f, 12f, 150f, player.transform);
        Require(lab.Value("dead") == 0, "An explosion six metres out killed the sniper.");
        SourceEntityIO.WeaponBlast(victim.Object.transform.position + Vector3.right, 6f, 150f, player.transform);
        Require(lab.Value("dead") == 1 && victim.Removed && SourceGameHooks.Corpses == corpses + 1, "A grenade at its feet did not drop the sniper.");
        SourceEntityIO.WeaponBlast(quiet.Object.transform.position + Vector3.right, 6f, 150f, player.transform);
        Require(lab.Value("dead") == 2 && SourceGameHooks.Corpses == corpses + 1, "NOCORPSE sniper left a corpse.");
        Debug.Log($"Source snipers verified: sight, {first:0.00} s paint, bullet damage, start off, sweep, blast only death and corpses.");
    }

    private static async Awaitable VerifyModelMobs(GameObject player)
    {
        var geometry = RealContent().Geometry;
        using var lab = new EntityLab(player, "model mob fixture");
        typeof(SourceEntityIO).GetField("visualGeometry", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(lab.Io, geometry);
        SourceEntityIO.Actor Model(string kind, string name, string model, Vector3 origin, string keys)
        {
            var obj = geometry.SpawnModel(model, 0, SourceBsp.World(origin), Quaternion.Euler(0, -90f, 0));
            Require(obj, model + " did not load.");
            return lab.Add(kind, FormattableString.Invariant($"'targetname' '{name}' 'model' '{model}' 'origin' '{origin.x} {origin.y} {origin.z}' {keys}"), obj);
        }
        const string arm = "models/props_combine/breen_arm.mdl", pod = "models/props_combine/stalkerpod_torso.mdl";
        var chair = Model("npc_furniture", "chair", arm, new Vector3(50000, 0, 0), lab.Count("OnDeath", "chairdead"));
        var extra = Model("monster_generic", "extra", pod, new Vector3(50000, 1000, 0), lab.Count("OnDeath", "extradead"));
        var copycat = Model("npc_puppet", "copycat", pod, new Vector3(50000, 2000, 0), "'animationtarget' 'extra'");
        var script = lab.Add("scripted_sequence", "'targetname' 'act' 'm_iszEntity' 'chair' 'm_iszPlay' 'eli_rotate_out' 'm_iszPostIdle' 'Retracted_idle_alyx' " +
            "'m_fMoveTo' '0' 'spawnflags' '4' 'origin' '50000 0 0' " + lab.Count("OnBeginSequence", "began") + " " + lab.Count("OnEndSequence", "ended"));
        lab.Io.StartMap();
        var acting = (SourceEntityIO.ModelMob)chair.Logic;
        Require(acting.Rig, "Furniture got no rig.");
        lab.Send(script, "BeginSequence");
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
        Require(lab.Value("began") == 1 && acting.Rig.Sequence.Equals("eli_rotate_out", StringComparison.OrdinalIgnoreCase),
            $"Chair script began {lab.Value("began")} times and plays '{acting.Rig.Sequence}'.");
        float length = acting.Rig.Data.Duration(acting.Rig.Data.FindSequence("eli_rotate_out"));
        Vector3[] pose = acting.Rig.Bones.Select(bone => bone.position).ToArray();
        await Awaitable.WaitForSecondsAsync(Mathf.Min(length * .5f, 1f));
        Require(acting.Rig.Bones.Select((bone, i) => Vector3.Distance(bone.position, pose[i])).Max() > .01f, "The arm never moved during its sequence.");
        Require(lab.Value("ended") == 0, "Chair script ended early.");
        for (float until = Time.time + length + 1f; Time.time < until && lab.Value("ended") == 0;) await Awaitable.NextFrameAsync();
        Require(lab.Value("ended") == 1 && acting.Rig.Sequence.Equals("Retracted_idle_alyx", StringComparison.OrdinalIgnoreCase),
            $"Chair script ended {lab.Value("ended")} times in '{acting.Rig.Sequence}'.");

        var lead = ((SourceEntityIO.ModelMob)extra.Logic).Rig;
        var follow = ((SourceEntityIO.ModelMob)copycat.Logic).Rig;
        lead.Play("Scream_03");
        await Awaitable.WaitForSecondsAsync(.3f);
        Require(follow.Sequence.Equals("Scream_03", StringComparison.OrdinalIgnoreCase) && Mathf.Abs(follow.Cycle - lead.Cycle) < .1f,
            $"Puppet plays '{follow.Sequence}' at {follow.Cycle} next to {lead.Cycle}.");

        chair.Logic.Hurt(5000f, SourceEntityIO.Hit.Blast, Vector3.zero, player);
        extra.Logic.Hurt(7f, SourceEntityIO.Hit.Bullet, Vector3.zero, player);
        Require(lab.Value("chairdead") == 0 && lab.Value("extradead") == 0, "Furniture or generic monster died too early.");
        extra.Logic.Hurt(1f, SourceEntityIO.Hit.Bullet, Vector3.zero, player);
        Require(lab.Value("extradead") == 1 && extra.Removed && !chair.Removed, "monster_generic outlived its 8 health.");
        Debug.Log("Source model mobs verified: scripted sequence, bone motion, post idle, puppet following and health rules.");
    }

    private static async Awaitable VerifyWeaponHooks(GameObject player)
    {
        using var lab = new EntityLab(player, "weapon hook fixture");
        var shot = lab.Box("func_breakable", "shot", new Vector3(50000, 0, 0), "'health' '30' " + lab.Count("OnBreak", "shotbroke"));
        var bombed = lab.Box("func_breakable", "bombed", new Vector3(50000, 400, 0), "'health' '30' " + lab.Count("OnBreak", "bombbroke"));
        var far = lab.Box("func_breakable", "far", new Vector3(50000, 2000, 0), "'health' '30' " + lab.Count("OnBreak", "farbroke"));
        lab.Add("npc_furniture", "'targetname' 'ear'"); // somebody with a brain so the map listens at all.
        lab.Io.StartMap();
        Physics.SyncTransforms();
        await Steps(2);
        var collider = shot.Object.GetComponentInChildren<Collider>();
        SourceEntityIO.WeaponHit(collider, 20f, collider.bounds.center, player.transform);
        Require(lab.Value("shotbroke") == 0, "Breakable gave up after 20 of 30 damage.");
        SourceEntityIO.WeaponHit(collider, 20f, collider.bounds.center, player.transform);
        SourceEntityIO.WeaponBlast(bombed.Object.transform.position + Vector3.up, 4f, 125f, player.transform);
        await Steps(2);
        Require(lab.Value("shotbroke") == 1 && lab.Value("bombbroke") == 1 && lab.Value("farbroke") == 0,
            $"Player bullets broke {lab.Value("shotbroke")}, the grenade broke {lab.Value("bombbroke")} and {lab.Value("farbroke")} far away.");
        Debug.Log("Source weapon hooks verified: player bullets and explosions damage map entities.");
    }

    private static async Awaitable VerifyMunitions(GameObject player)
    {
        using var lab = new EntityLab(player, "munition fixture");
        var geometry = RealContent().Geometry;
        typeof(SourceEntityIO).GetField("visualGeometry", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(lab.Io, geometry);
        SourceEntityIO.Actor At(string kind, string name, Vector3 at, string keys = "") =>
            lab.Add(kind, FormattableString.Invariant($"'targetname' '{name}' 'origin' '{at.x} {at.y} {at.z}' {keys}"));
        void Still(SourceEntityIO.Actor actor) => actor.Object.GetComponent<Rigidbody>().useGravity = false;

        var frag = At("npc_grenade_frag", "frag", new Vector3(50000, 0, 0));
        lab.Box("func_breakable", "near", new Vector3(50100, 0, 0), "'health' '20' " + lab.Count("OnBreak", "near"));
        lab.Box("func_breakable", "away", new Vector3(50400, 0, 0), "'health' '1' " + lab.Count("OnBreak", "away"));
        var tough = At("npc_grenade_frag", "tough", new Vector3(50000, 3000, 0));
        var dud = At("grenade_helicopter", "dud", new Vector3(50000, 6000, 0), "'spawnflags' '65536' " + lab.Count("OnPhysGunOnlyPickup", "picked"));
        var thrown = At("grenade_helicopter", "thrown", new Vector3(50000, 9000, 200));
        lab.Box("func_brush", "floor", new Vector3(50000, 9000, -20));
        var crate = lab.Box("prop_physics", "crate", new Vector3(50000, 12000, 0), lab.Count("OnPhysGunPickup", "grabs") + " " + lab.Count("OnPhysGunDrop", "drops") +
            " " + lab.Count("OnPhysGunPunt", "punts"));
        lab.Io.StartMap();
        foreach (var bomb in new[] { frag, tough, dud, thrown }) Still(bomb);
        Physics.SyncTransforms();
        await Awaitable.WaitForSecondsAsync(.3f);
        Require(!frag.Removed && !((SourceEntityIO.FragGrenade)frag.Logic).Armed, "An unset frag grenade armed itself.");
        lab.Send(frag, "SetTimer", ".5");
        await Awaitable.WaitForSecondsAsync(.35f);
        Require(!frag.Removed && lab.Io.PuffCount("sprites/redglow1") == 1, "Frag grenade went early or has no glow.");
        await Awaitable.WaitForSecondsAsync(.3f);
        Require(frag.Removed && lab.Value("near") == 1 && lab.Value("away") == 0,
            $"Frag grenade gone: {frag.Removed}, broke {lab.Value("near")} near and {lab.Value("away")} past its radius.");
        tough.Logic.Hurt(50f, SourceEntityIO.Hit.Bullet, Vector3.zero, player);
        Require(!tough.Removed, "A bullet set off a frag grenade.");
        tough.Logic.Hurt(50f, SourceEntityIO.Hit.Blast, Vector3.zero, player);
        Require(tough.Removed, "A blast left a frag grenade alone.");

        var bombLogic = (SourceEntityIO.HelicopterBomb)dud.Logic;
        Require(!bombLogic.Active, "Dud bomb was live.");
        SourceEntityIO.WeaponHands(dud.Object.GetComponent<Rigidbody>(), SourceEntityIO.HandUse.Grab);
        SourceEntityIO.WeaponHands(dud.Object.GetComponent<Rigidbody>(), SourceEntityIO.HandUse.Drop);
        SourceEntityIO.WeaponHands(dud.Object.GetComponent<Rigidbody>(), SourceEntityIO.HandUse.Grab);
        Require(bombLogic.Active && lab.Value("picked") == 1, $"Grabbed bomb active: {bombLogic.Active}, output {lab.Value("picked")}.");
        lab.Send(dud, "ExplodeIn", ".3");
        await Awaitable.WaitForSecondsAsync(.45f);
        Require(dud.Removed, "ExplodeIn left the bomb whole.");
        var body = thrown.Object.GetComponent<Rigidbody>();
        SourceEntityIO.WeaponHands(body, SourceEntityIO.HandUse.Launch);
        body.linearVelocity = Vector3.down * 10f;
        await Steps(40);
        Require(thrown.Removed, "Punted bomb bounced instead of blowing up.");

        var crateBody = crate.Object.GetComponent<Rigidbody>();
        foreach (var use in new[] { SourceEntityIO.HandUse.Grab, SourceEntityIO.HandUse.Drop, SourceEntityIO.HandUse.Punt }) SourceEntityIO.WeaponHands(crateBody, use);
        Require(lab.Value("grabs") == 2 && lab.Value("drops") == 1 && lab.Value("punts") == 1,
            $"Crate saw {lab.Value("grabs")} pickups, {lab.Value("drops")} drops, {lab.Value("punts")} punts.");

        // flares and the emp want a second map, this one has craters.
        using var lights = new EntityLab(player, "flare fixture");
        typeof(SourceEntityIO).GetField("visualGeometry", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(lights.Io, geometry);
        var dark = lights.Add("env_flare", "'targetname' 'dark' 'origin' '50000 0 0' 'scale' '1' 'spawnflags' '12'");
        var shot = lights.Add("env_flare", "'targetname' 'shot' 'origin' '50000 2000 0' 'angles' '0 0 0' 'scale' '1' 'spawnflags' '12'");
        lights.Box("func_brush", "wall", new Vector3(50260, 2000, 0)).Object.transform.localScale *= 5f;
        lights.Box("info_target", "victim", new Vector3(50100, 4000, 0));
        var emp = lights.Add("env_alyxemp", "'targetname' 'emp' 'origin' '50000 4000 0' 'target' 'victim'");
        lights.Io.StartMap();
        Physics.SyncTransforms();
        await Awaitable.WaitForSecondsAsync(.1f);
        var flare = (SourceEntityIO.Flare)dark.Logic;
        Require(!flare.Lit && lights.Io.PuffCount("effects/redflare") == 0, "Start off flare was burning.");
        lights.Send(dark, "Start", "30");
        await Awaitable.WaitForSecondsAsync(.5f);
        Require(flare.Lit && lights.Io.PuffCount("effects/redflare") == 1 && lights.Io.PuffCount("particle/particle_smokegrenade") >= 3 &&
            dark.Object.GetComponentInChildren<Light>().enabled, $"Flare lit {flare.Lit}, {lights.Io.PuffCount("particle/particle_smokegrenade")} smoke.");
        lights.Send(dark, "Die", ".1");
        await Awaitable.WaitForSecondsAsync(.25f);
        Require(dark.Removed && lights.Io.PuffCount("effects/redflare") == 0, "Burnt out flare hung around.");
        var flying = (SourceEntityIO.Flare)shot.Logic;
        lights.Send(shot, "Launch", "800");
        Require(flying.Flying && Mathf.Abs(flying.Velocity.magnitude - 800f) < 1f && Vector3.Dot(flying.Velocity.normalized, Vector3.right) > .99f, $"Flare launched at {flying.Velocity}.");
        for (float until = Time.time + 1f; Time.time < until && flying.Velocity.x > 0f;) await Awaitable.FixedUpdateAsync();
        Require(flying.Velocity.x < -500f, $"Flare did not bounce off the wall: {flying.Velocity}.");

        var zap = (SourceEntityIO.AlyxEmp)emp.Logic;
        lights.Send(emp, "StartCharge", ".2");
        await Awaitable.WaitForSecondsAsync(.3f);
        Require(zap.Current == "Charging" && !zap.Zapping && lights.Io.PuffCount("effects/ar2_altfire1b") > 0, "EMP did not charge.");
        lights.Send(emp, "StartDischarge");
        Require(zap.Zapping, "EMP discharge has no beam.");
        lights.Send(emp, "Stop", "0");
        Require(!zap.Zapping && zap.Current == "Off", "EMP kept zapping.");
        Debug.Log("Source munitions verified: frag timer, radius and damage types, helicopter bomb duds, pickup and impact, physgun outputs, flares and the emp.");
    }

    private static async Awaitable VerifyLaunchers(GameObject player)
    {
        using var lab = new EntityLab(player, "launcher fixture");
        const string missile = "'missilemodel' 'models/weapons/w_missile.mdl' 'launchspeed' '400' 'damage' '40' 'damageradius' '100' 'launchdelay' '5' 'maxrange' '8000' ";
        var homer = lab.Add("npc_launcher", "'targetname' 'homer' 'origin' '50000 0 0' 'homingspeed' '1200' 'homingstrength' '60' 'homingdelay' '.1' 'homingrampup' '.2' " +
            "'homingduration' '5' 'homingrampdown' '1' " + missile + lab.Count("OnLaunch", "launched"));
        lab.Box("func_breakable", "victim", new Vector3(51200, 0, 200), "'health' '10' " + lab.Count("OnBreak", "hit"));
        lab.Box("func_breakable", "bystander", new Vector3(50000, 1200, 200), "'health' '10' " + lab.Count("OnBreak", "missed"));
        var pather = lab.Add("npc_launcher", "'targetname' 'pather' 'origin' '50000 5000 0' 'pathcornername' 'c1' " + missile);
        lab.Add("path_corner", "'targetname' 'c1' 'target' 'c2' 'origin' '50600 5000 0'");
        lab.Add("path_corner", "'targetname' 'c2' 'target' 'c3' 'origin' '50600 6000 0'");
        lab.Add("path_corner", "'targetname' 'c3' 'origin' '50600 7000 0'");
        // the rocket turns 300 units early and starts falling at the last corner, so the wall sits on the middle one.
        lab.Box("func_breakable", "end", new Vector3(50600, 6000, 0), "'health' '10' " + lab.Count("OnBreak", "arrived")).Object.transform.localScale *= 4f;
        lab.Io.StartMap();
        Physics.SyncTransforms();
        await Awaitable.WaitForSecondsAsync(.3f);
        Require(lab.Value("launched") == 0, "Switched off launcher fired.");
        lab.Send(homer, "SetEnemyEntity", "victim");
        lab.Send(homer, "TurnOn");
        lab.Send(pather, "FireOnce");
        for (float until = Time.time + 6f; Time.time < until && (lab.Value("hit") == 0 || lab.Value("arrived") == 0);) await Awaitable.FixedUpdateAsync();
        Require(lab.Value("launched") == 1 && lab.Value("hit") == 1 && lab.Value("missed") == 0 && lab.Value("arrived") == 1,
            $"Launcher fired {lab.Value("launched")}, homer hit {lab.Value("hit")}, stray hits {lab.Value("missed")}, path rocket arrived {lab.Value("arrived")}.");
        Debug.Log("Source launchers verified: off state, homing hit, launch delay and path corner rocket.");
    }

    private static SourceEntityIO.Actor ModelActor(EntityLab lab, SourceGeometry geometry, string kind, string name, string model, Vector3 origin, string keys = "")
    {
        var obj = geometry.SpawnModel(model, 0, SourceBsp.World(origin), Quaternion.identity, true);
        Require(obj, model + " did not load.");
        return lab.Add(kind, FormattableString.Invariant($"'targetname' '{name}' 'model' '{model}' 'origin' '{origin.x} {origin.y} {origin.z}' {keys}"), obj);
    }

    private static EntityLab ContentLab(GameObject player, string name, out SourceGeometry geometry, string game = "d1_canals_01.bsp")
    {
        var lab = new EntityLab(player, name);
        geometry = RealContent(game).Geometry;
        typeof(SourceEntityIO).GetField("visualGeometry", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(lab.Io, geometry);
        return lab;
    }

    private static void Ground(EntityLab lab, Vector3 origin, float size)
    {
        var floor = lab.Box("func_brush", "ground", origin).Object;
        floor.transform.localScale = new Vector3(size, 32f, size) * SourceBsp.Units;
    }

    private static async Awaitable VerifyEnergyCores(GameObject player)
    {
        await Steps(1);
        HL2FXLibrary.Instance = new HL2FXLibrary();
        try
        {
            using var lab = new EntityLab(player, "energy core fixture");
            var quiet = lab.Box("env_citadel_energy_core", "core", new Vector3(95000, 0, 0), "'scale' '2.5' 'spawnflags' '1'");
            lab.Box("env_citadel_energy_core", "running", new Vector3(95100, 0, 0), "'spawnflags' '2'");
            var cores = HL2FXLibrary.Instance.Cores;
            Require(cores.Count == 2 && cores[0].scale == 2.5f && cores[1].scale == 1f, "The energy cores were not made at their size.");
            Require(cores[0].noParticles && !cores[1].noParticles, "An energy core lost its no particles flag.");
            Require(cores[0].Calls.Count == 0 && string.Join(",", cores[1].Calls) == "discharge", "Only the start on core should be running.");
            lab.Send(quiet, "StartCharge", "1.5");
            lab.Send(quiet, "StartDischarge");
            lab.Send(quiet, "Stop", "3");
            string calls = string.Join(",", cores[0].Calls);
            Require(calls == FormattableString.Invariant($"charge {1.5f},discharge,stop 3"), "The energy core heard " + calls + ".");
            Require(cores[1].Calls.Count == 1, "One core answered for the other.");
        }
        finally { HL2FXLibrary.Instance = null; }
    }

    private static async Awaitable VerifyVehicleDrivers(GameObject player)
    {
        using var lab = ContentLab(player, "apc fixture", out var geometry);
        NpcFactory(lab);
        Ground(lab, new Vector3(60000, 0, -16), 12000f);
        const string model = "models/combine_apc.mdl";
        var apc = ModelActor(lab, geometry, "prop_vehicle_apc", "apc", model, new Vector3(60000, 0, 4), lab.Count("OnDeath", "dead") + " " +
            lab.Count("OnDamagedByPlayer", "hurt") + " " + lab.Count("OnFiredMissile", "missiles"));
        var driver = lab.Add("npc_vehicledriver", "'targetname' 'driver' 'vehicle' 'apc' 'spawnflags' '65536' 'drivermaxspeed' '1' 'driverminspeed' '.4'");
        lab.Add("path_track", "'targetname' 'p1' 'target' 'p2' 'origin' '60000 900 0' " + lab.Count("OnPass", "first"));
        lab.Add("path_track", "'targetname' 'p2' 'target' 'p3' 'origin' '60900 1500 0' " + lab.Count("OnPass", "second"));
        lab.Add("path_track", "'targetname' 'p3' 'origin' '62000 1500 0' " + lab.Count("OnPass", "last"));
        var tank = ModelActor(lab, geometry, "prop_vehicle_apc", "gunner", model, new Vector3(60000, -3000, 4), lab.Count("OnFiredMissile", "volley"));
        var shooter = lab.Add("npc_apcdriver", "'targetname' 'shooter' 'vehicle' 'gunner'");
        lab.Io.StartMap();
        Physics.SyncTransforms();
        await Steps(50);
        var truck = (SourceEntityIO.Apc)apc.Logic;
        var brain = (SourceEntityIO.VehicleDriver)driver.Logic;
        Vector3 start = apc.Object.transform.position;
        Require(apc.Object.GetComponentsInChildren<WheelCollider>().All(wheel => wheel.isGrounded) && apc.Object.transform.up.y > .98f,
            $"APC does not stand on its wheels, up {apc.Object.transform.up}, at {start}.");
        await Steps(25);
        Require(Vector3.Distance(start, apc.Object.transform.position) < .1f && !brain.Driving, "Inactive driver wandered off.");
        lab.Send(driver, "GotoPathCorner", "p1");
        float top = 0f;
        for (float until = Time.time + 14f; Time.time < until && lab.Value("last") == 0;)
        {
            await Awaitable.FixedUpdateAsync();
            top = Mathf.Max(top, truck.Body.linearVelocity.magnitude / SourceBsp.Units);
        }
        Require(lab.Value("first") == 1 && lab.Value("second") == 1 && lab.Value("last") == 1,
            $"APC passed {lab.Value("first")}/{lab.Value("second")}/{lab.Value("last")}, now at {apc.Object.transform.position} heading for '{brain.Heading}', top speed {top:0}.");
        Require(top is > 200f and < 700f, $"APC top speed was {top:0} units.");
        await Awaitable.WaitForSecondsAsync(2.5f);
        Require(truck.Body.linearVelocity.magnitude / SourceBsp.Units < 40f, "APC never stopped at the end of the road.");

        // guns up close, rockets from far away.
        lab.Io.PollPlayer(player.GetComponent<Collider>());
        var gun = (SourceEntityIO.Apc)tank.Logic;
        int bullets = SourceGameHooks.Bullets.Count, traced = SourceGameHooks.Tracers;
        player.transform.position = SourceBsp.World(new Vector3(60000, -2200, 60));
        Physics.SyncTransforms();
        await Awaitable.WaitForSecondsAsync(1.2f);
        int fired = SourceGameHooks.Bullets.Count - bullets;
        Require(fired is >= 5 and <= 10 && SourceGameHooks.Tracers - traced == fired && lab.Value("volley") == 0, $"APC gun fired {fired} rounds and {lab.Value("volley")} rockets, {SourceGameHooks.Tracers - traced} tracers up close, {((SourceEntityIO.VehicleDriver)shooter.Logic).Aim}.");
        player.transform.position = SourceBsp.World(new Vector3(60000, 0, 60));
        Physics.SyncTransforms();
        await Awaitable.WaitForSecondsAsync(2f);
        Require(lab.Value("volley") is >= 1 and <= 2, $"APC sent {lab.Value("volley")} rockets.");
        lab.Send(shooter, "DisableFiring");
        float sent = lab.Value("volley");
        await Awaitable.WaitForSecondsAsync(1.8f);
        Require(lab.Value("volley") == sent, "DisableFiring did not stop the rockets.");
        player.transform.position = Vector3.up * 2000f;

        apc.Logic.Hurt(5000f, SourceEntityIO.Hit.Bullet, start, player);
        Require(lab.Value("dead") == 0 && lab.Value("hurt") == 1 && truck.CurrentHealth == 750f, "Bullets hurt the APC.");
        apc.Logic.Hurt(800f, SourceEntityIO.Hit.Blast, start, player);
        Require(lab.Value("dead") == 1 && !truck.Working, "The APC shrugged off 800 blast damage.");
        await Awaitable.WaitForSecondsAsync(2f);
        Require(apc.Removed && driver.Removed && lab.Io.Actors.Count(actor => actor.Entity.Keys.Get("model").Contains("combine_apc_destroyed")) == 6,
            $"Dead APC removed {apc.Removed}, driver removed {driver.Removed}, gibs {lab.Io.Actors.Count(actor => actor.Entity.Keys.Get("model").Contains("combine_apc_destroyed"))}.");
        Debug.Log($"Source vehicle drivers verified: wheels, path following at up to {top:0} units, stop, {fired} gun rounds, rockets, damage split, last volley and gibs.");
    }

    private static async Awaitable VerifyCranes(GameObject player)
    {
        using var lab = ContentLab(player, "crane fixture", out var geometry);
        Ground(lab, new Vector3(70000, 0, -16), 6000f);
        var crane = ModelActor(lab, geometry, "prop_vehicle_crane", "crane", "models/Cranes/crane_docks.mdl", new Vector3(70000, 0, 700), "'magnetname' 'magnet'");
        // the mapper hangs it straight down from the arm, so ask a spare crane where that is.
        var spare = geometry.SpawnModel("models/Cranes/crane_docks.mdl", 0, SourceBsp.World(new Vector3(70000, 0, 700)), Quaternion.identity, false);
        var spareRig = geometry.Rig(spare, "models/Cranes/crane_docks.mdl", 0);
        spareRig.Pose();
        Vector3 end = spareRig.Attachment("cable_tip").position / SourceBsp.Units;
        UnityEngine.Object.DestroyImmediate(spare);
        var tip = new Vector3(end.x, end.z, 900); // the arm sinks about 400 units on its way out.
        var magnet = ModelActor(lab, geometry, "phys_magnet", "magnet", "models/props_wasteland/cranemagnet01a.mdl", tip, "'massscale' '1000' " + lab.Count("OnMagnetAttach", "stuck"));
        var driver = lab.Add("npc_cranedriver", "'targetname' 'driver' 'vehicle' 'crane' 'releasepause' '1' 'spawnflags' '65536' " + lab.Count("OnPickedUpObject", "picked") + " " +
            lab.Count("OnPausingBeforeDrop", "pausing") + " " + lab.Count("OnDroppedObject", "dropped"));
        var jeep = ModelActor(lab, geometry, "prop_vehicle_jeep", "jeep", "models/buggy.mdl", new Vector3(70500, 1000, 10));
        lab.Add("info_target", "'targetname' 'spot' 'origin' '69400 1000 0'");
        lab.Io.StartMap();
        Physics.SyncTransforms();
        await Steps(50);
        var hook = (SourceEntityIO.Magnet)magnet.Logic;
        var arm = (SourceEntityIO.Crane)crane.Logic;
        Require(!hook.On && magnet.Object.transform.position.y > 1f, $"Magnet hangs at {magnet.Object.transform.position}, on {hook.On}.");
        lab.Send(driver, "ForcePickup", "jeep");
        for (float until = Time.time + 25f; Time.time < until && lab.Value("picked") == 0;) await Awaitable.FixedUpdateAsync();
        string state = $"{((SourceEntityIO.CraneDriver)driver.Logic).Doing}, tip {arm.Tip}, magnet {magnet.Object.transform.position}, jeep {jeep.Object.transform.position}, load {hook.Load}";
        Require(lab.Value("picked") == 1 && lab.Value("stuck") >= 1, "Crane never picked the jeep up: " + state);
        lab.Send(driver, "ForceDrop", "spot");
        await Awaitable.WaitForSecondsAsync(6f);
        Require(jeep.Object.transform.position.y > .5f, $"Jeep never left the ground: {jeep.Object.transform.position}.");
        for (float until = Time.time + 25f; Time.time < until && lab.Value("dropped") == 0;) await Awaitable.FixedUpdateAsync();
        state = $"{((SourceEntityIO.CraneDriver)driver.Logic).Doing}, tip {arm.Tip}, magnet {magnet.Object.transform.position}, speed {hook.Body.linearVelocity.magnitude}, jeep {jeep.Object.transform.position}, load {hook.Load}";
        // measured when it lets go. what a buggy does after falling off a crane is its own business.
        Vector3 off = jeep.Object.transform.position - SourceBsp.World(new Vector3(69400, 1000, 0));
        float height = off.y;
        off.y = 0f;
        Require(lab.Value("pausing") == 1 && lab.Value("dropped") == 1 && hook.Count == 0, "Crane never let go: " + state);
        Require(off.magnitude < 100f * SourceBsp.Units, $"Crane let the jeep go {off.magnitude / SourceBsp.Units:0} units off target.");
        await Awaitable.WaitForSecondsAsync(3f);
        Require(height - jeep.Object.transform.position.y > 4f, $"Jeep did not fall: {height} then {jeep.Object.transform.position.y}.");
        Debug.Log($"Source cranes verified: magnet cable, jeep pickup, pause, drop {off.magnitude / SourceBsp.Units:0} units from the target.");
    }

    // the hinge key is a point, ragdoll constraints have a frame of their own, and rust is worth a thousand each.
    private static async Awaitable VerifyHinges(GameObject player)
    {
        using var lab = new EntityLab(player, "hinge fixture");
        Rigidbody Slab(string name, float x)
        {
            var slab = lab.Box("func_physbox", name, new Vector3(x, 0, 0));
            slab.Object.transform.localScale = Vector3.one * (32f * SourceBsp.Units);
            if (!slab.Object.TryGetComponent<Rigidbody>(out var body)) body = slab.Object.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.isKinematic = false;
            body.mass = 5f;
            body.angularDamping = 0f;
            body.maxAngularVelocity = 50f;
            return body;
        }
        async Awaitable<float> Push(Rigidbody body, Vector3 axis, float torque, int steps = 100)
        {
            var from = body.rotation;
            for (int i = 0; i < steps; i++)
            {
                body.AddTorque(axis * torque);
                await Awaitable.FixedUpdateAsync();
            }
            (body.rotation * Quaternion.Inverse(from)).ToAngleAxis(out float angle, out var about);
            if (angle > 180f) angle -= 360f;
            return angle * Vector3.Dot(about, axis);
        }
        void Rest(Rigidbody body, Quaternion turn, Vector3 at)
        {
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.transform.SetPositionAndRotation(at, turn);
            Physics.SyncTransforms();
        }

        var (door, stiff, lop, slack) = (Slab("door", 80000), Slab("stiff", 81000), Slab("lop", 82000), Slab("slack", 83000));
        await Steps(2);
        var hinge = lab.Add("phys_hinge", "'targetname' 'h1' 'origin' '79984 0 0' 'hingeaxis' '79984 0 20' 'attach1' 'door' 'spawnflags' '1'");
        var rusty = lab.Add("phys_hinge", "'targetname' 'h2' 'origin' '80984 0 0' 'hingeaxis' '80984 20 .02' 'attach1' 'stiff' 'spawnflags' '1' 'hingefriction' '10'");
        var bent = lab.Add("phys_ragdollconstraint", "'targetname' 'r1' 'origin' '82000 0 0' 'angles' '0 90 0' 'attach1' 'lop' 'xmin' '0' 'xmax' '0' 'ymin' '-35' 'ymax' '0' 'zmin' '0' 'zmax' '0'");
        var loose = lab.Add("phys_ragdollconstraint", "'targetname' 'r2' 'origin' '83000 0 0' 'attach1' 'slack' 'spawnflags' '2'");
        // maps list the joint before the thing it holds half the time. it still has to hold from the first step.
        var early = lab.Add("phys_constraint", "'targetname' 'c1' 'origin' '84000 0 0' 'attach1' 'late'");
        Require(early.Constraint.Waiting, "A constraint with nothing to hold didn't wait.");
        var late = Slab("late", 84000);
        late.useGravity = true;
        lab.Io.StartMap();
        Require(early.Constraint.Active, "The joint wasn't there when the map started.");
        await Steps(60);
        Require(Vector3.Distance(late.position, SourceBsp.World(new Vector3(84000, 0, 0))) < .01f, "It fell before anything caught it.");
        Require(hinge.Constraint.Hinge && Mathf.Abs(hinge.Constraint.Hinge.axis.y) > .999f, $"The door hinge points along {hinge.Constraint.Hinge?.axis}.");
        Require(Mathf.Abs(rusty.Constraint.Hinge.axis.z) > .9999f && rusty.Constraint.Hinge.axis.y == 0f, $"The sloppy hinge didn't snap: {rusty.Constraint.Hinge.axis}.");
        float corner = 16f * SourceBsp.Units, turned = await Push(door, Vector3.up, 2f, 40);
        Vector3 pin = SourceBsp.World(new Vector3(79984, 0, 0));
        Require(Mathf.Abs(turned) > 10f && Vector3.Dot(door.transform.up, Vector3.up) > .999f && Mathf.Abs(Vector3.Distance(door.position, pin) - corner) < .01f, $"The door swung {turned} degrees and ended up {Vector3.Distance(door.position, pin)} m from its pin.");

        float limit = 10f * 1000f * SourceBsp.Units * Physics.gravity.magnitude / 600f;
        float held = await Push(stiff, Vector3.forward, limit * .5f, 50), slipped = await Push(stiff, Vector3.forward, limit * 1.5f, 50);
        Require(Mathf.Abs(held) < 1f && Mathf.Abs(slipped) > 8f, $"Rust held {held} and let go {slipped} degrees.");

        // source y at yaw 90 is minus source x, and positive source angles turn the other way over here.
        var (rest, home) = (lop.rotation, lop.position);
        Vector3 frame = Quaternion.AngleAxis(-90f, Vector3.up) * Vector3.forward;
        Require(Quaternion.Angle(rest, Quaternion.identity) < .5f, $"The lopsided one was left leaning {Quaternion.Angle(rest, Quaternion.identity)} degrees.");
        float free = await Push(lop, frame, 1f);
        Rest(lop, rest, home);
        float blocked = await Push(lop, -frame, 1f);
        Require(free is > 31f and < 39f && Mathf.Abs(blocked) < 4f, $"A 35 degree joint bent {free} one way and {blocked} the other.");
        Rest(lop, rest, home);
        Require(Mathf.Abs(await Push(lop, Vector3.up, 1f)) < 3f, "A locked axis turned.");

        slack.linearVelocity = Vector3.right;
        await Steps(20);
        Require(slack.position.x - SourceBsp.World(new Vector3(83000, 0, 0)).x > .3f && Quaternion.Angle(slack.rotation, Quaternion.identity) < 3f, "The free moving one can't move.");
        Debug.Log($"Source hinges verified: door {turned:0}, rust {held:0.0}/{slipped:0}, lopsided {free:0}/{blocked:0}, free movement.");
    }

    // npc clips are air to you before and after a toggle, and a fence is only as solid as valve says it is.
    private static async Awaitable VerifyCollisionDeals(GameObject player)
    {
        using var lab = ContentLab(player, "collision fixture", out var geometry);
        var clip = lab.Box("func_brush", "npc clip", new Vector3(70000, 0, 0), "'Solidity' '0'");
        var wall = lab.Box("func_brush", "real wall", new Vector3(70400, 0, 0), "'Solidity' '0'");
        SourceCollision.Set(clip.Object, SourceMask.Npc);
        // a floor with a top and nothing else, like terrain. one thing starts half sunk in it, the others are thin and in a hurry.
        var ground = new GameObject("terrain");
        ground.transform.SetParent(lab.Io.transform, false);
        ground.transform.position = SourceBsp.World(new Vector3(72000, 0, 0));
        ground.AddComponent<MeshCollider>().sharedMesh = geometry.Own(new Mesh
        {
            vertices = new[] { new Vector3(-9, 0, -9), new Vector3(-9, 0, 9), new Vector3(9, 0, 9), new Vector3(9, 0, -9) }, triangles = new[] { 0, 1, 2, 0, 2, 3 }
        });
        var brick = lab.Box("prop_physics", "sunken brick", new Vector3(72000, -200, -4));
        brick.Object.transform.localScale = new Vector3(.3f, .4f, .3f);
        var signs = Enumerable.Range(0, 12).Select(i => lab.Box("prop_physics", "sign " + i, new Vector3(71800 + i * 40, 100, 60))).ToArray();
        lab.Io.BindCollision();
        var body = new GameObject("walker");
        body.transform.SetParent(geometry.Root.transform, false);
        body.transform.position = SourceBsp.World(new Vector3(70000, 2000, 0));
        var head = body.AddComponent<SphereCollider>();
        lab.Io.FilterContacts(body, SourceMask.Player);
        lab.Io.StartMap();
        var (gone, solid) = (clip.Object.GetComponent<Collider>(), wall.Object.GetComponent<Collider>());
        Require(Physics.GetIgnoreCollision(head, gone) && !Physics.GetIgnoreCollision(head, solid), "The clip started out wrong.");
        for (int i = 0; i < signs.Length; i++)
        {
            signs[i].Object.transform.localScale = new Vector3(.6f, .012f, .6f);
            var sign = signs[i].Object.GetComponent<Rigidbody>();
            sign.rotation = Quaternion.Euler(i * 7f, i * 31f, 0f);
            sign.linearVelocity = Vector3.down * (3f + i * 2f);
            sign.angularVelocity = new Vector3(i, 0f, 5f);
        }
        await Steps(120);
        float floorAt = ground.transform.position.y;
        Require(brick.Object.transform.position.y > floorAt + .1f, $"The brick sank to {brick.Object.transform.position.y - floorAt} m.");
        Require(signs.All(sign => sign.Object.transform.position.y > floorAt - .02f), $"{signs.Count(sign => sign.Object.transform.position.y <= floorAt - .02f)} signs of 12 went through the floor.");
        for (int round = 0; round < 3; round++)
        {
            foreach (var brush in new[] { clip, wall }) lab.Io.Input(brush, "Disable", "", player);
            await Steps(2);
            foreach (var brush in new[] { clip, wall }) lab.Io.Input(brush, "Enable", "", player);
            await Steps(2);
            Require(gone.enabled && Physics.GetIgnoreCollision(head, gone) && !Physics.GetIgnoreCollision(head, solid), $"Toggle {round} turned a npc clip into a wall.");
        }
        body.SetActive(false);
        await Steps(2);
        body.SetActive(true);
        await Steps(2);
        Require(Physics.GetIgnoreCollision(head, gone), "Going away and coming back made the clip solid.");
        clip.Object.SetActive(false);
        await Steps(2);
        clip.Object.SetActive(true);
        await Steps(2);
        Require(Physics.GetIgnoreCollision(head, gone), "Hiding the whole clip made it solid.");

        float unit = SourceBsp.Units * SourceBsp.Units * SourceBsp.Units;
        var spot = new Vector3(71000, 0, 0);
        foreach (var (model, volume, pieces) in new[] { ("models/props_wasteland/exterior_fence003a.mdl", 10684.698f, 5), ("./models/props_wasteland/exterior_fence003b.mdl", 4505.586f, 0) })
        {
            var fence = ModelActor(lab, geometry, "prop_dynamic", "fence", model, spot, "");
            var hulls = fence.Object.GetComponentsInChildren<MeshCollider>();
            float sum = 0f;
            foreach (var hull in hulls)
            {
                Require(hull.convex, "A fence piece is hollow.");
                var (points, order) = (hull.sharedMesh.vertices, hull.sharedMesh.triangles);
                float own = 0f;
                for (int i = 0; i < order.Length; i += 3) own += Vector3.Dot(points[order[i]], Vector3.Cross(points[order[i + 1]], points[order[i + 2]])) / 6f;
                sum += Mathf.Abs(own) / unit;
            }
            Require((pieces == 0 || hulls.Length == pieces) && Mathf.Abs(sum - volume) < volume * .03f, $"{model} is {sum:0} units of solid in {hulls.Length} pieces, Valve says {volume:0}.");
            spot.y += 400f;
        }
        Debug.Log($"Source collision deals verified: toggles, respawns and fence volumes.");
    }

    // the citadel's lightning is twelve pictures a second, its shields breathe, and its walls have grit on them.
    private static async Awaitable VerifyMaterialProxies(GameObject player)
    {
        using var lab = ContentLab(player, "proxy fixture", out var geometry, "ep1_citadel_03.bsp");
        Require(geometry.Proxies, "No proxy runner on the map.");
        GameObject Quad(string material)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            obj.transform.SetParent(geometry.Root.transform, false);
            obj.GetComponent<Renderer>().sharedMaterial = geometry.SurfaceMaterial(material, -1);
            return obj;
        }
        Material Of(GameObject obj) => obj.GetComponent<Renderer>().sharedMaterial;
        var lightning = Quad("models/props_combine/cit_lightning001");
        var pictures = new HashSet<Texture>();
        var core = Quad("models/props_combine/cit_corebright");
        var splode = Quad("models/props_combine/cit_splode1");
        var copy = geometry.Own(new Material(Of(core)));
        float low = 1f, high = 0f;
        for (float end = Time.time + 1.2f; Time.time < end;)
        {
            await Awaitable.NextFrameAsync();
            pictures.Add(Of(lightning).GetTexture("_BaseMap"));
            float alpha = Of(core).GetFloat("_SourceProxyAlpha");
            low = Mathf.Min(low, alpha);
            high = Mathf.Max(high, alpha);
        }
        Require(pictures.Count >= 5 && !pictures.Contains(null), $"Citadel lightning showed {pictures.Count} pictures in a second.");
        Require(low is >= .899f and < .93f && high is > .97f and <= 1.001f, $"Core light pulsed between {low} and {high}, Valve says .9 to 1.");
        Require(copy.GetFloat("_SourceProxyAlpha") == Of(core).GetFloat("_SourceProxyAlpha") && copy.GetFloat("_Opacity") == 1f, "A copied material stopped moving.");
        Vector4 scroll = Of(splode).GetVector("_SourceTextureScroll");
        Require(Mathf.Abs(scroll.x - .08f) < .001f && Mathf.Abs(scroll.y) < .001f && Mathf.Abs(scroll.z) < .001f && Mathf.Abs(scroll.w - .2f) < .001f, $"Two scrolls became {scroll}.");

        var shield = Quad("effects/com_shield003a");
        shield.transform.position = Camera.main ? Camera.main.transform.position : Vector3.zero;
        await Awaitable.WaitForSecondsAsync(5.3f);
        var near = Of(shield).GetTexture("_BaseMap");
        shield.transform.position += Vector3.forward * (400f * SourceBsp.Units);
        await Awaitable.WaitForSecondsAsync(.2f);
        Require(Of(shield).GetTexture("_BaseMap") != near, "The shield doesn't care how far away you are.");

        var refract = Of(Quad("models/props_combine/com_shield001a"));
        Require(refract.GetVector("_SourceScreen").w == 1f && refract.GetTexture("_BaseMap").name.Contains("com_shield001a"), "Refracting shield lost its color.");
        var ball = Of(Quad("models/props_combine/core_sheet"));
        Require(ball.GetFloat("_SourceMode") == 7f && ball.GetTexture("_LayerMap") && ball.GetTexture("_BlendMask") && ball.GetTexture("_NormalMap"), "The core has no core.");

        // these are the only details in the game, and walls used to go without.
        var wall = Of(Quad("brick/brickwall017b"));
        Require(Mathf.Abs(wall.GetVector("_Terrain").y - .8f) < .001f && wall.GetTexture("_DetailMap").name.Contains("noise_detail"), "Brick wall lost its detail.");

        var tear = Quad("models/effects/intro_tearshape");
        Require(geometry.SetMaterialVar(tear, "models/effects/intro_tearshape", "$refractamount", .37f), "material_modify_control found nothing to modify.");
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
        Require(Mathf.Abs(Of(tear).GetVector("_SourceScreen").z - .37f) < .001f, "$refractamount never arrived.");
        Require(Mathf.Abs(Of(tear).GetVector("_RefractTint").w * 192f * SourceBsp.Units - 1f) < .001f && refract.GetVector("_RefractTint").w == 0f, "The tear forgot its depth mask, or the shield got one.");
        Debug.Log($"Source material proxies verified: {pictures.Count} lightning pictures, pulse, double scroll, proximity, shield tint, core, wall detail and remote control.");
    }

    private static async Awaitable VerifyRides(GameObject player)
    {
        using var lab = new EntityLab(player, "ride fixture");
        NpcFactory(lab);
        SourceRide.Garage = true;
        try
        {
            Ground(lab, new Vector3(60000, 20000, -16), 4000f);
            var car = lab.Box("prop_vehicle_jeep", "jeep", new Vector3(60000, 20000, 40), "'model' 'models/vehicle.mdl' 'vehiclelocked' '1' 'CargoVisible' '1' " +
                lab.Count("PlayerOn", "on") + " " + lab.Count("PlayerOff", "off") + " " + lab.Count("OnCompanionEnteredVehicle", "in") + " " + lab.Count("OnCompanionExitedVehicle", "out"));
            var boat = lab.Box("prop_vehicle_airboat", "boat", new Vector3(60400, 20000, 40), "'model' 'models/airboat.mdl' 'EnableGun' '0'");
            var alyx = lab.Add("npc_alyx", "'targetname' 'alyx' 'origin' '60150 20000 0'");
            var ball = lab.Box("prop_coreball", "core", new Vector3(61000, 20000, 40));
            var map = car.Object;
            lab.Io.StartMap();
            if (!alyx.Npc) lab.Send(alyx, "Spawn");
            await Steps(3);
            var dinghy = SourceRide.Current;
            Require(boat.Object == dinghy.Object && !dinghy.Gun, "Airboat kept a gun the mapper never gave it.");
            lab.Send(boat, "EnableGun", "1");
            Require(dinghy.Gun, "EnableGun did nothing.");
            Require(car.Object != map && !map.activeSelf && car.Object.name == "fixture car", "Map jeep was not swapped for a real one.");
            // both cars came out of the same garage. the boat was last, so find the jeep's through its logic.
            var ride = (SourceRide)typeof(SourceEntityIO.Car).GetField("ride", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(car.Logic);
            Require(ride.Hopper && !ride.RadarOn && ride.EntranceLocked && ride.ExitLocked, $"Jalopy started with hopper {ride.Hopper}, radar {ride.RadarOn}, locks {ride.EntranceLocked}/{ride.ExitLocked}.");
            Require(!ride.TryEnter() && lab.Value("on") == 0, "Got into a locked car.");
            lab.Send(car, "Unlock");
            Require(ride.TryEnter() && lab.Value("on") == 1, "PlayerOn never fired.");
            lab.Send(car, "LockExit");
            Require(!ride.TryLeave(), "LockExit let the player out.");
            lab.Send(car, "UnlockExit");
            lab.Send(car, "LockEntrance");
            Require(ride.TryLeave() && lab.Value("off") == 1 && !ride.TryEnter(), "LockEntrance or PlayerOff is broken.");
            lab.Send(car, "TurnOff");
            Require(ride.EngineOff, "TurnOff left the engine on.");
            lab.Send(car, "TurnOn");
            lab.Send(car, "EnableRadar");
            lab.Send(car, "EnableRadarDetectEnemies");
            lab.Send(car, "AddBusterToCargo");
            Require(!ride.EngineOff && ride.RadarOn && ride.Enemies && ride.Busters == 1, "Radar, buster or engine input got lost.");
            var body = car.Object.GetComponent<Rigidbody>();
            lab.Send(car, "DisablePhysGun");
            Require(SourceEntityIO.PhysGunLocked(body), "DisablePhysGun did nothing.");
            lab.Send(car, "EnablePhysGun");
            Require(!SourceEntityIO.PhysGunLocked(body), "EnablePhysGun did nothing.");
            lab.Send(car, "CreateLinkController");
            lab.Send(car, "CreateLinkController");
            int links = lab.Io.Actors.Count(actor => !actor.Removed && actor.Entity.Kind == "info_radial_link_controller");
            lab.Send(car, "DestroyLinkController");
            Require(links == 2 && !lab.Io.Actors.Any(actor => !actor.Removed && actor.Entity.Kind == "info_radial_link_controller"), $"Car made {links} link controllers.");

            lab.Send(alyx, "EnterVehicleImmediately", "jeep");
            await Awaitable.WaitForSecondsAsync(.3f);
            Require(lab.Value("in") == 1, "Alyx never got in.");
            body.isKinematic = true;
            car.Object.transform.position += Vector3.right * 5f;
            await Awaitable.WaitForSecondsAsync(.2f);
            float gap = Vector3.Distance(alyx.Npc.transform.position, car.Object.transform.position);
            Require(gap < 1.5f, $"The car left without Alyx, {gap:0.0} m.");
            lab.Send(alyx, "ExitVehicle");
            await Awaitable.WaitForSecondsAsync(.5f);
            Require(lab.Value("out") == 1 && Vector3.Distance(alyx.Npc.transform.position, car.Object.transform.position) > 1.2f, "Alyx never got out.");

            Vector3 size = ball.Object.transform.localScale;
            lab.Send(ball, "SetScaleZ", "3 0");
            lab.Send(ball, "SetScaleX", "2 .4");
            await Awaitable.WaitForSecondsAsync(.2f);
            float half = ball.Object.transform.localScale.x / size.x;
            await Awaitable.WaitForSecondsAsync(.4f);
            Vector3 grown = ball.Object.transform.localScale;
            Require(half is > 1.1f and < 1.9f && Mathf.Abs(grown.x / size.x - 2f) < .01f && Mathf.Abs(grown.y / size.y - 3f) < .01f && Mathf.Abs(grown.z / size.z - 1f) < .01f,
                $"Core scaled from {size} to {grown}, {half:0.00} halfway.");
            Debug.Log("Source rides verified: swap, locks, engine, gun, radar, hopper, buster, physgun, link controllers, passenger and core scaling.");
        }
        finally
        {
            SourceRide.Garage = false;
            SourceRide.Current = null;
        }
    }

    private static async Awaitable VerifyPods(GameObject player)
    {
        using var lab = ContentLab(player, "pod fixture", out var geometry);
        const string model = "models/vehicles/prisoner_pod_inner.mdl";
        var pod = ModelActor(lab, geometry, "prop_vehicle_prisoner_pod", "pod", model, new Vector3(80000, 0, 200), lab.Count("OnOpen", "open") + " " +
            lab.Count("OnClose", "close") + " " + lab.Count("PlayerOn", "on") + " " + lab.Count("PlayerOff", "off"));
        lab.Io.StartMap();
        lab.Io.PollPlayer(player.GetComponent<Collider>());
        await Steps(3);
        var seat = (SourceEntityIO.Pod)pod.Logic;
        try
        {
            lab.Send(pod, "Open");
            await Until(() => lab.Value("open") == 1, 6f);
            Require(lab.Value("open") == 1 && !seat.Locked, $"Pod never opened, doing '{seat.Doing}'.");
            await Awaitable.WaitForSecondsAsync(3f);
            lab.Send(pod, "Close");
            await Until(() => lab.Value("close") == 1, 6f);
            Require(lab.Value("close") == 1 && seat.Locked, $"Pod never closed, doing '{seat.Doing}'.");
            await Awaitable.WaitForSecondsAsync(2f);

            // the map gets you in whether it's locked or not. getting out is another story.
            lab.Send(pod, "EnterVehicleImmediate");
            await Steps(3);
            Require(seat.Seated && !seat.Busy && lab.Value("on") == 1, "EnterVehicleImmediate did not seat the player.");
            Vector3 eyes = SourceCameraRig.LastSeat.position;
            Require(Vector3.Distance(eyes, pod.Object.transform.position) < 80f * SourceBsp.Units, $"Pod view sits at {eyes}, pod at {pod.Object.transform.position}.");
            pod.Object.transform.position += Vector3.up * 2f;
            await Steps(3);
            await Awaitable.NextFrameAsync();
            Require(Mathf.Abs(SourceCameraRig.LastSeat.position.y - eyes.y - 2f) < .05f, "The pod moved and left your eyes behind.");
            await Press();
            Require(seat.Seated && !seat.Busy, "Climbed out of a locked pod.");
            lab.Send(pod, "Unlock");
            await Press();
            await Until(() => lab.Value("off") == 1, 8f);
            Vector3 left = SourceCameraRig.LastExit.position - pod.Object.transform.position;
            Require(lab.Value("off") == 1 && !seat.Seated && new Vector2(left.x, left.z).magnitude > 30f * SourceBsp.Units, $"Exit ended {left} from the pod, seated {seat.Seated}.");

            lab.Send(pod, "Unlock");
            lab.Send(pod, "EnterVehicle");
            await Steps(2);
            Require(seat.Seated && seat.Busy && lab.Value("on") == 2, "EnterVehicle skipped the climb.");
            await Until(() => !seat.Busy, 10f);
            Require(!seat.Busy && seat.Locked && lab.Value("close") == 2, $"Pod did not shut behind the player, locked {seat.Locked}, closes {lab.Value("close")}.");
            Debug.Log("Source pods verified: open and close events, immediate and walked entry, moving view, lock and exit point.");
        }
        finally { SourceGameHooks.LeaveHeld = false; }
    }

    private static async Awaitable Press()
    {
        SourceGameHooks.LeaveHeld = false;
        await Awaitable.WaitForSecondsAsync(.15f);
        SourceGameHooks.LeaveHeld = true;
        await Awaitable.WaitForSecondsAsync(.15f);
        SourceGameHooks.LeaveHeld = false;
    }

    private static async Awaitable Until(Func<bool> done, float seconds)
    {
        for (float end = Time.time + seconds; Time.time < end && !done();) await Awaitable.FixedUpdateAsync();
    }

    private static async Awaitable VerifyCraneSeat(GameObject player)
    {
        using var lab = ContentLab(player, "crane seat fixture", out var geometry);
        const string model = "models/Cranes/crane_docks.mdl";
        var crane = ModelActor(lab, geometry, "prop_vehicle_crane", "crane", model, new Vector3(70000, 30000, 700), "'magnetname' 'magnet' 'vehiclelocked' '1' " +
            lab.Count("PlayerOn", "on") + " " + lab.Count("PlayerOff", "off"));
        var magnet = ModelActor(lab, geometry, "phys_magnet", "magnet", "models/props_wasteland/cranemagnet01a.mdl", new Vector3(70000, 30000, 900));
        lab.Io.StartMap();
        lab.Io.PollPlayer(player.GetComponent<Collider>());
        await Steps(25);
        var arm = (SourceEntityIO.Crane)crane.Logic;
        try
        {
            lab.Send(crane, "ForcePlayerIn");
            Require(!arm.Manned, "Got into a locked crane.");
            lab.Send(crane, "Unlock");
            lab.Send(crane, "ForcePlayerIn");
            Require(arm.Manned && lab.Value("on") == 1, "Crane seat stayed empty.");
            Quaternion before = crane.Object.transform.rotation;
            SourceGameHooks.DriveStick = new Vector2(1f, 1f);
            await Awaitable.WaitForSecondsAsync(1.5f);
            Require(Mathf.Abs(arm.Turning) > .3f && arm.ExtensionRate > .005f, $"Crane turns at {arm.Turning} and extends at {arm.ExtensionRate}.");
            Require(Quaternion.Angle(before, crane.Object.transform.rotation) > .1f, "Crane did not turn.");
            await Press();
            Require(arm.Manned, "Jumped off a crane while it was swinging.");
            SourceGameHooks.DriveStick = Vector2.zero;
            await Awaitable.WaitForSecondsAsync(2f);
            Require(arm.Turning == 0f, "Crane never stopped turning.");
            float height = magnet.Object.transform.position.y;
            SourceGameHooks.AttackHeld = true;
            await Awaitable.WaitForSecondsAsync(1.2f);
            SourceGameHooks.AttackHeld = false;
            float low = magnet.Object.transform.position.y;
            Require(height - low > .5f, $"Magnet went from {height} to {low}.");
            await Press();
            Require(!arm.Manned && lab.Value("off") == 1, "Could not leave the crane.");
            Debug.Log("Source crane seat verified: lock, entry, turning, reach, magnet drop and exit.");
        }
        finally
        {
            SourceGameHooks.DriveStick = Vector2.zero;
            SourceGameHooks.AttackHeld = SourceGameHooks.LeaveHeld = false;
        }
    }

    // d1_trainstation_04. a jeep by name, a combine truck by looks.
    private static async Awaitable VerifyMapTrucks(GameObject player)
    {
        using var lab = ContentLab(player, "truck fixture", out var geometry);
        NpcFactory(lab);
        Ground(lab, new Vector3(60000, 40000, -16), 12000f);
        var truck = ModelActor(lab, geometry, "prop_vehicle_jeep", "truck", "models/combine_apc.mdl", new Vector3(60000, 40000, 4), lab.Count("OnDeath", "dead"));
        var driver = lab.Add("npc_vehicledriver", "'targetname' 'driver' 'vehicle' 'truck' 'spawnflags' '65536' 'drivermaxspeed' '1' 'driverminspeed' '.4'");
        lab.Add("path_track", "'targetname' 'p1' 'origin' '60000 41200 0' " + lab.Count("OnPass", "passed"));
        lab.Io.StartMap();
        Physics.SyncTransforms();
        await Steps(50);
        lab.Send(truck, "Lock");
        lab.Send(driver, "GotoPathCorner", "p1");
        await Until(() => lab.Value("passed") == 1, 12f);
        Require(lab.Value("passed") == 1, $"Truck got stuck at {truck.Object.transform.position}.");
        truck.Logic.Hurt(5000f, SourceEntityIO.Hit.Blast, truck.Object.transform.position, player);
        await Steps(10);
        Require(lab.Value("dead") == 0 && !truck.Removed, "A plain truck blew up like an APC.");
        Debug.Log("Source map trucks verified: driven by a vehicle driver, no guns and no health.");
    }

    private static async Awaitable VerifyAdvisors(GameObject player)
    {
        using var lab = ContentLab(player, "advisor fixture", out var geometry, "ep2_outland_01.bsp");
        Ground(lab, new Vector3(80000, 0, -16), 4000f);
        var advisor = ModelActor(lab, geometry, "npc_advisor", "advisor", "models/advisor.mdl", new Vector3(80000, 0, 60),
            "'levitationarea' 'area' 'staging_ent_names' 'stage' " + lab.Count("OnPickingThrowable", "picking") + " " + lab.Count("OnThrowWarn", "warned") + " " + lab.Count("OnThrow", "threw"));
        var area = lab.Box("trigger_multiple", "area", new Vector3(80400, 0, 100)).Object;
        area.transform.localScale = new Vector3(400f, 400f, 400f) * SourceBsp.Units;
        area.GetComponent<Collider>().isTrigger = true;
        lab.Add("info_target", "'targetname' 'stage' 'origin' '80200 0 250'");
        var crate = lab.Box("prop_physics", "crate", new Vector3(80400, 0, 40), "", 40f);
        crate.Object.GetComponent<Rigidbody>().useGravity = true;
        var heavy = lab.Box("prop_physics", "heavy", new Vector3(80500, 80, 40), "", 400f);
        heavy.Object.GetComponent<Rigidbody>().useGravity = true;
        lab.Io.StartMap();
        var brain = (SourceEntityIO.Advisor)advisor.Logic;
        Require(brain.Rig && brain.Rig.Data.SequenceCount > 0, "Advisor found no animations in its included model.");
        var before = brain.Rig.Bones.Select(bone => bone.localRotation).ToArray();
        await Awaitable.WaitForSecondsAsync(.6f);
        float turned = brain.Rig.Bones.Select((bone, i) => Quaternion.Angle(before[i], bone.localRotation)).Max();
        Require(brain.Rig.Sequence == "idle" && turned > .5f, $"Advisor is frozen in '{brain.Rig.Sequence}' at {brain.Rig.Cycle}, turned {turned} degrees.");
        lab.Send(advisor, "ELightOn");
        Require(brain.Glowing, "Advisor light stayed off.");
        lab.Send(advisor, "ELightOff");
        Require(!brain.Glowing && lab.Value("threw") == 0, "Advisor light stayed on, or it threw things at nobody.");
        player.transform.position = SourceBsp.World(new Vector3(80200, 1200, 60));
        Physics.SyncTransforms();
        lab.Io.PollPlayer(player.GetComponent<Collider>());
        var body = crate.Object.GetComponent<Rigidbody>();
        float rest = body.position.y, highest = rest, fastest = 0f, closest = float.PositiveInfinity;
        for (float until = Time.time + 9f; Time.time < until && lab.Value("threw") == 0;)
        {
            await Awaitable.FixedUpdateAsync();
            highest = Mathf.Max(highest, body.position.y);
            closest = Mathf.Min(closest, Vector3.Distance(body.position, SourceBsp.World(new Vector3(80200, 0, 250))));
        }
        for (int i = 0; i < 5; i++) { await Awaitable.FixedUpdateAsync(); fastest = Mathf.Max(fastest, body.linearVelocity.magnitude / SourceBsp.Units); }
        Require(lab.Value("picking") == 1 && lab.Value("warned") == 1 && lab.Value("threw") == 1,
            $"Advisor picked {lab.Value("picking")}, warned {lab.Value("warned")}, threw {lab.Value("threw")}, now {brain.Doing} with {brain.Floating} floating.");
        Require(highest > rest + .3f && closest < .3f && fastest is > 1000f and < 1200f, $"Crate rose {highest - rest}, got within {closest} of the stage, flew at {fastest:0}.");
        Require(heavy.Object.transform.position.y < .6f, "Advisor lifted four hundred kilos.");
        player.transform.position = Vector3.up * 2000f;
        Debug.Log($"Source advisors verified: included animation '{brain.Rig.Sequence}', light, levitation, staging, warning and a {fastest:0} unit throw.");
    }

    private static async Awaitable VerifyTankTrains(GameObject player)
    {
        using var lab = new EntityLab(player, "tank train fixture");
        var train = lab.Box("func_tanktrain", "train", new Vector3(50000, 0, 0), "'health' '100' 'speed' '200' 'startspeed' '0' 'target' 't1' " + lab.Count("OnDeath", "dead"));
        lab.Add("path_track", "'targetname' 't1' 'target' 't2' 'origin' '50000 0 0'");
        lab.Add("path_track", "'targetname' 't2' 'origin' '50600 0 0'");
        lab.Io.StartMap();
        Vector3 start = train.Object.transform.position;
        lab.Send(train, "StartForward");
        await Awaitable.WaitForSecondsAsync(1f);
        Require(Vector3.Distance(start, train.Object.transform.position) > 1f, "Tank train never left the station.");
        train.Logic.Hurt(500f, SourceEntityIO.Hit.Bullet, start, player);
        Require(lab.Value("dead") == 0, "Bullets killed the tank train.");
        train.Logic.Hurt(60f, SourceEntityIO.Hit.Blast, start, player);
        train.Logic.Hurt(60f, SourceEntityIO.Hit.Blast, start, player);
        train.Logic.Hurt(60f, SourceEntityIO.Hit.Blast, start, player);
        Require(lab.Value("dead") == 1, $"Tank train died {lab.Value("dead")} times.");
        Debug.Log("Source tank trains verified: track movement and blast only health.");
    }

    private static async Awaitable VerifyMines(GameObject player)
    {
        using var lab = new EntityLab(player, "mine fixture");
        NpcFactory(lab);
        Action pull = null;
        void Bind(GNPC npc, Action pulled) => pull = pulled;
        SourceGameHooks.MineBound += Bind;
        try
        {
            var mine = lab.Add("combine_mine", "'targetname' 'mine' 'origin' '50000 0 0' " + lab.Count("OnPulledUp", "pulled"));
            lab.Io.StartMap();
            Require(mine.Npc && pull != null, "combine_mine never spawned.");
            pull();
            await Awaitable.NextFrameAsync();
            Require(lab.Value("pulled") == 1, "OnPulledUp never fired.");
            int before = SourceGameHooks.MinesDisarmed;
            lab.Send(mine, "Disarm");
            Require(SourceGameHooks.MinesDisarmed == before + 1, "Disarm never reached the mine.");
        }
        finally { SourceGameHooks.MineBound -= Bind; }
        Debug.Log("Source mines verified: spawn, OnPulledUp and Disarm wiring (the hopper itself needs the game).");
    }

    private static Rigidbody Body(SourceEntityIO.Actor actor) => actor.Object.GetComponent<Rigidbody>();

    private static async Awaitable VerifyForceDevices(GameObject player)
    {
        using var lab = new EntityLab(player, "force fixture");
        float unit = SourceBsp.Units, dt = Time.fixedDeltaTime;
        SourceEntityIO.Actor Crate(string name, float x, string keys = "") => lab.Box("prop_physics", name, new Vector3(80000 + x, 0, 0), keys);
        var pushed = Crate("pushed", 0);
        var heavy = Crate("heavy", 300);
        Body(heavy).mass = 80f;
        // 1 start on, 2 force, 16 mass independent, 32 ignore the position.
        lab.Add("phys_thruster", "'attach1' 'pushed' 'force' '100' 'angles' '0 0 0' 'spawnflags' '51' 'forcetime' '.5' 'origin' '80000 0 0'");
        var thruster = lab.Add("phys_thruster", "'attach1' 'heavy' 'force' '800' 'angles' '0 90 0' 'spawnflags' '34' 'origin' '80300 0 0'");
        var twisted = Crate("twisted", 600);
        lab.Add("phys_torque", "'attach1' 'twisted' 'force' '90' 'axis' '80600 0 100' 'spawnflags' '1' 'origin' '80600 0 0'");
        var wheel = Crate("wheel", 900);
        var motor = lab.Add("phys_motor", "'targetname' 'motor' 'attach1' 'wheel' 'axis' '80900 0 100' 'speed' '360' 'spinup' '1' 'inertiafactor' '1' 'spawnflags' '5' 'origin' '80900 0 0'");
        var leaning = Crate("leaning", 1200, "'angles' '0 0 0'");
        leaning.Object.transform.rotation = Quaternion.identity;
        lab.Add("phys_keepupright", "'attach1' 'leaning' 'angularlimit' '15'");
        var hung = Crate("hung", 1500);
        Body(hung).useGravity = true;
        var spring = lab.Add("phys_spring", "'attach1' 'hung' 'constant' '400' 'damping' '40' 'relativedamping' '.1' 'springaxis' '81500 0 0' 'origin' '81500 0 100'");
        var stiff = Crate("stiff", 1800);
        lab.Add("phys_spring", "'attach1' 'stiff' 'constant' '50000' 'damping' '0' 'length' '80' 'springaxis' '81800 0 0' 'origin' '81800 0 100'");
        var lopsided = Crate("lopsided", 2100);
        var center = lab.Add("info_mass_center", "'target' 'lopsided' 'origin' '82100 8 0'");
        lab.Io.StartMap();
        Body(leaning).transform.rotation = Quaternion.AngleAxis(60f, Vector3.forward);
        Physics.SyncTransforms();
        await Steps(3);
        Require(center.Removed && Vector3.Distance(Body(lopsided).worldCenterOfMass, SourceBsp.World(new Vector3(82100, 8, 0))) < .01f,
            $"Mass center landed at {Body(lopsided).worldCenterOfMass}.");
        lab.Send(thruster, "Activate");
        float began = Time.fixedTime;
        await Steps(Mathf.CeilToInt(1f / dt));
        float ran = Time.fixedTime - began;
        float sped = Body(pushed).linearVelocity.x / unit, slow = Body(heavy).linearVelocity.magnitude / unit;
        // 100 units a second squared for half a second, and 800 force on 80 kilos is 10.
        Require(Mathf.Abs(sped - 50f) < 4f, $"Thruster left the crate at {sped} units a second instead of 50.");
        Require(Mathf.Abs(slow - 10f * ran) < 1f && Body(heavy).linearVelocity.z > 0f, $"Heavy crate moves {Body(heavy).linearVelocity / unit} after {ran} seconds.");
        float twist = -Body(twisted).angularVelocity.y * Mathf.Rad2Deg;
        Require(twist > 80f && Mathf.Abs(Body(twisted).angularVelocity.x) < .01f, $"Torque spins {twist} degrees a second.");
        float turning = -Body(wheel).angularVelocity.y * Mathf.Rad2Deg;
        for (float until = Time.time + 3f; Time.time < until && turning < 330f;) { await Awaitable.FixedUpdateAsync(); turning = -Body(wheel).angularVelocity.y * Mathf.Rad2Deg; }
        Require(turning > 300f && turning < 420f, $"Motor turns {turning} of 360 degrees a second.");
        lab.Send(motor, "SetSpeed", "90");
        await Awaitable.WaitForSecondsAsync(3f);
        turning = -Body(wheel).angularVelocity.y * Mathf.Rad2Deg;
        Require(Mathf.Abs(turning - 90f) < 20f, $"Motor turns {turning} after asking for 90.");
        float tilt = Vector3.Angle(leaning.Object.transform.up, Vector3.up);
        Require(tilt < 5f, $"Keep upright left it leaning {tilt} degrees.");
        float sag = -hung.Object.transform.position.y / unit, expect = Body(hung).mass * -Physics.gravity.y / 400f / unit;
        Require(Mathf.Abs(sag - expect) < 6f, $"Spring sagged {sag} units, hooke says {expect}.");
        float gap = Vector3.Distance(stiff.Object.transform.position, SourceBsp.World(new Vector3(81800, 0, 100))) / unit;
        Require(Mathf.Abs(gap - 80f) < 25f, $"Stiff spring exploded, it is {gap} units long.");
        lab.Send(spring, "SetSpringLength", "50");
        await Awaitable.WaitForSecondsAsync(4f);
        float shorter = -hung.Object.transform.position.y / unit;
        Require(sag - shorter > 35f, $"Shorter spring moved it from {sag} to {shorter}.");
        Debug.Log($"Source force devices verified: thruster {sped:0} units a second, torque {twist:0} and motor {turning:0} degrees a second, upright within {tilt:0.0}, spring sag {sag:0.0} of {expect:0.0}.");
    }

    private static async Awaitable VerifyConversions(GameObject player)
    {
        using var lab = new EntityLab(player, "convert fixture");
        var shelf = lab.Box("func_brush", "shelf", new Vector3(84000, 0, 0));
        var convert = lab.Add("phys_convert", "'targetname' 'convert' 'target' 'shelf' 'massoverride' '35' " + lab.Count("OnConvert", "converted"));
        var blade = lab.Box("prop_physics", "blade", new Vector3(84300, 0, 0), "'spawnflags' '8' " + lab.Count("OnMotionEnabled", "moving"));
        var fixup = lab.Add("point_enable_motion_fixup", "'parentname' 'blade' 'origin' '84300 0 40' 'angles' '0 90 0'");
        lab.Io.StartMap();
        await Steps(2);
        lab.Send(fixup, "SetParent", "blade"); // the map loader does this from parentname, the lab has no loader.
        Require(!shelf.Object.GetComponent<Rigidbody>() && Body(blade).isKinematic, "Things moved before anybody asked.");
        lab.Send(convert, "ConvertTarget");
        lab.Send(blade, "EnableMotion");
        await Steps(3);
        Require(lab.Value("converted") == 1 && Body(shelf) && !Body(shelf).isKinematic && Mathf.Approximately(Body(shelf).mass, 35f), "Shelf never became physics.");
        Vector3 off = blade.Object.transform.position - SourceBsp.World(new Vector3(84300, 0, 40));
        Require(fixup.Removed && lab.Value("moving") == 1 && !Body(blade).isKinematic && off.magnitude < .02f, $"Blade is {off} away from its fixup.");
        await Steps(20);
        Require(shelf.Object.transform.position.y < -.01f, "Shelf hangs in the air.");
        Debug.Log("Source conversions verified: brush to physics with mass override, and the motion fixup pose.");
    }

    private static async Awaitable VerifyRagdollMagnets(GameObject player)
    {
        using var lab = new EntityLab(player, "magnet fixture");
        NpcFactory(lab);
        var near = lab.Add("phys_ragdollmagnet", "'targetname' 'near' 'radius' '200' 'force' '8500' 'origin' '86100 0 0'");
        var bar = lab.Add("phys_ragdollmagnet", "'targetname' 'bar' 'radius' '60' 'force' '1000' 'spawnflags' '2' 'origin' '86000 50 -100' 'axis' '86000 50 100' 'StartDisabled' '1'");
        lab.Add("phys_ragdollmagnet", "'targetname' 'far' 'radius' '100' 'force' '90000' 'origin' '87000 0 0'");
        var soldier = lab.Add("npc_citizen", "'targetname' 'victim' 'origin' '86000 0 0'");
        lab.Io.StartMap();
        await Steps(3);
        Require(soldier.Npc, "No citizen to throw around.");
        Vector3 center = SourceBsp.World(new Vector3(86000, 0, 0));
        Require(lab.Io.BestMagnet(soldier, center) == near.Logic, "Wrong magnet for a plain death.");
        lab.Send(bar, "Enable");
        Require(lab.Io.BestMagnet(soldier, center) == bar.Logic, "Bar magnet is closer but was ignored.");
        Require(lab.Io.BestMagnet(soldier, center + Vector3.up * (150f * SourceBsp.Units)) == near.Logic, "Bar magnet reaches past its own end.");
        lab.Send(bar, "Disable");
        var doll = new GameObject("doll");
        doll.transform.SetParent(lab.Root.transform);
        doll.transform.position = center;
        var part = doll.AddComponent<Rigidbody>();
        part.useGravity = false;
        soldier.Npc.RagdollClaim?.Invoke(doll);
        await Steps(2);
        float speed = part.linearVelocity.x / SourceBsp.Units;
        Require(speed > 80f && speed < 105f, $"Magnet threw the body at {speed} units a second instead of about 100.");
        Debug.Log($"Source ragdoll magnets verified: radius, bar volume, enable, and a {speed:0} unit a second throw.");
    }

    private static async Awaitable VerifyCannisters(GameObject player)
    {
        using var lab = ContentLab(player, "cannister fixture", out var geometry);
        const string model = "models/props_c17/canister02a.mdl";
        SourceEntityIO.Actor Bottle(string name, float x, string keys) => ModelActor(lab, geometry, "physics_cannister", name, model, new Vector3(88000 + x, 0, 0),
            "'thrust' '1000' 'fuel' '1' 'expdamage' '100' 'health' '25' " + keys);
        var rocket = Bottle("rocket", 0, lab.Count("OnActivate", "lit"));
        var bomb = Bottle("bomb", 1500, "");
        lab.Box("func_breakable", "victim", new Vector3(89600, 0, 0), "'health' '20' " + lab.Count("OnBreak", "caught"));
        lab.Box("func_breakable", "lucky", new Vector3(89900, 0, 0), "'health' '1' " + lab.Count("OnBreak", "spared"));
        lab.Io.StartMap();
        await Steps(2);
        foreach (var bottle in new[] { rocket, bomb }) Body(bottle).useGravity = false;
        Vector3 from = rocket.Object.transform.position;
        lab.Send(rocket, "Activate");
        await Steps(Mathf.CeilToInt(.6f / Time.fixedDeltaTime));
        float flown = Vector3.Distance(from, rocket.Object.transform.position) / SourceBsp.Units, speed = Body(rocket).linearVelocity.magnitude;
        var engine = (SourceEntityIO.Cannister)rocket.Logic;
        Require(lab.Value("lit") == 1 && engine.Burning && flown > 40f, $"Cannister flew {flown} units.");
        await Awaitable.WaitForSecondsAsync(.8f);
        Require(!engine.Burning, "Cannister never ran dry.");
        var logic = bomb.Logic;
        logic.Hurt(10f, SourceEntityIO.Hit.Bullet, Vector3.zero, player);
        Require(!bomb.Removed, "Cannister died of a scratch.");
        logic.Hurt(20f, SourceEntityIO.Hit.Bullet, Vector3.zero, player);
        await Steps(3);
        Require(bomb.Removed, "Cannister survived losing all its health.");
        Require(lab.Value("caught") == 1 && lab.Value("spared") == 0, $"Cannister blast broke {lab.Value("caught")} boxes at 100 units and {lab.Value("spared")} at 400.");
        Debug.Log($"Source cannisters verified: {flown:0} units of flight, {speed:0.0} meters a second, fuel, and a blast that reaches 100 units and not 400.");
    }

    private static async Awaitable VerifyMotionTriggers(GameObject player)
    {
        using var lab = new EntityLab(player, "motion fixture");
        float unit = SourceBsp.Units;
        SourceEntityIO.Actor Zone(string kind, float x, string keys)
        {
            var zone = lab.Box(kind, kind + x, new Vector3(90000 + x, 0, 0), "'spawnflags' '8' " + keys);
            zone.Object.transform.localScale = Vector3.one * (400f * unit);
            return zone;
        }
        var floaty = Zone("trigger_vphysics_motion", 0, "'SetGravityScale' '0'");
        var windy = Zone("trigger_vphysics_motion", 1000, "'SetLinearForce' '100' 'SetLinearForceAngles' '0 0 0'");
        var slow = Zone("trigger_vphysics_motion", 2000, "'SetVelocityLimit' '50'");
        var inside = lab.Box("prop_physics", "inside", new Vector3(90000, 0, 0));
        var outside = lab.Box("prop_physics", "outside", new Vector3(90500, 0, 0));
        var blown = lab.Box("prop_physics", "blown", new Vector3(91000, 0, 0));
        var fast = lab.Box("prop_physics", "fast", new Vector3(92000, 0, 0));
        Body(inside).useGravity = Body(outside).useGravity = true;
        lab.Io.StartMap();
        Physics.SyncTransforms();
        await Steps(2);
        Body(fast).linearVelocity = Vector3.right * (300f * unit);
        await Steps(25);
        float fell = -inside.Object.transform.position.y / unit, dropped = -outside.Object.transform.position.y / unit;
        Require(fell < dropped * .25f, $"Zero gravity fell {fell} units, normal gravity {dropped}.");
        Require(Body(blown).linearVelocity.x / unit > 30f, $"Wind only got {Body(blown).linearVelocity.x / unit}.");
        Require(Body(fast).linearVelocity.magnitude / unit < 60f, $"Speed limit let {Body(fast).linearVelocity.magnitude / unit} through.");
        lab.Send(floaty, "SetGravityScale", "1");
        float before = Body(inside).linearVelocity.y;
        await Steps(10);
        Require(Body(inside).linearVelocity.y < before - .5f, "SetGravityScale did nothing.");
        lab.Send(slow, "SetVelocityLimitTime", "0 1");
        Debug.Log($"Source motion triggers verified: gravity {fell:0.0} against {dropped:0.0} units, wind, speed limit and inputs.");
    }

    private static async Awaitable VerifyPlayerRules(GameObject player)
    {
        using var lab = new EntityLab(player, "player rule fixture");
        var hull = player.GetComponent<Collider>();
        Vector3 home = player.transform.position;
        try
        {
            SourceEntityIO.Actor Zone(string kind, float x, string keys)
            {
                var zone = lab.Box(kind, kind + x, new Vector3(94000 + x, 0, 0), keys);
                zone.Object.transform.localScale = Vector3.one * (300f * SourceBsp.Units);
                return zone;
            }
            void Stand(float x) { player.transform.position = SourceBsp.World(new Vector3(94000 + x, 0, 0)); Physics.SyncTransforms(); lab.Io.PollPlayer(hull); }
            Zone("trigger_playermovement", 0, "'spawnflags' '2049'");
            var pool = Zone("trigger_waterydeath", 1000, "'spawnflags' '1'");
            Zone("trigger_vphysics_motion", 2000, "'spawnflags' '1'");
            var leash = lab.Add("point_playermoveconstraint", "'origin' '97000 0 0' 'radius' '400' 'width' '200' 'speedfactor' '.2' " + lab.Count("OnConstraintBroken", "broken"));
            lab.Io.StartMap();
            await Steps(2);
            Stand(0);
            Require(SourcePlayerRules.AutoDuck, "No duck in the duck zone.");
            Stand(500);
            Require(!SourcePlayerRules.AutoDuck, "Still ducking outside.");
            Stand(2000);
            Require(SourcePlayerRules.Grounded, "Jumping works in the stasis field.");
            Stand(1000);
            Require(!SourcePlayerRules.Grounded, "Jump lock survived the field.");
            var fish = (SourceEntityIO.WateryDeath)pool.Logic;
            for (float until = Time.time + 1.1f; Time.time < until;) { await Awaitable.FixedUpdateAsync(); lab.Io.PollPlayer(hull); }
            Require(fish.Pain is >= 4f and <= 8f, $"Leeches bite for {fish.Pain} after a second.");
            Stand(3000);
            lab.Send(leash, "TurnOn");
            Vector3 feet = new(hull.bounds.center.x, hull.bounds.min.y, hull.bounds.center.z), center = SourceBsp.World(new Vector3(97000, 0, 0));
            Require(SourcePlayerRules.SpeedScale(center + Vector3.right * (100f * SourceBsp.Units), Vector3.right) == 1f, "Slow in the middle.");
            float half = SourcePlayerRules.SpeedScale(center + Vector3.right * (300f * SourceBsp.Units), Vector3.right);
            Require(Mathf.Abs(half - .6f) < .01f, $"Halfway through the ring is {half} instead of .6.");
            Require(SourcePlayerRules.SpeedScale(center + Vector3.right * (300f * SourceBsp.Units), Vector3.left) == 1f, "Slow while walking back in.");
            await Steps(10);
            Require(lab.Value("broken") == 0, "Leash broke while standing on it.");
            Stand(4000);
            await Steps(10);
            Require(lab.Value("broken") == 1 && SourcePlayerRules.SpeedScale(feet, Vector3.right) == 1f, $"Leash broke {lab.Value("broken")} times.");
            Debug.Log($"Source player rules verified: auto duck, stasis jump lock, leech bites at {fish.Pain:0}, and the movement leash.");
        }
        finally { player.transform.position = home; Physics.SyncTransforms(); }
    }

    private static async Awaitable VerifyVehicleClips(GameObject player)
    {
        using var lab = new EntityLab(player, "clip fixture");
        var wall = lab.Box("func_vehicleclip", "wall", new Vector3(98200, 0, 0));
        wall.Object.transform.localScale = new Vector3(20f, 4000f, 4000f) * SourceBsp.Units;
        var crate = lab.Box("prop_physics", "clip_crate", new Vector3(98000, 0, 0));
        var car = lab.Box("prop_vehicle_airboat", "clip_car", new Vector3(98000, 300, 0));
        var late = lab.Box("prop_vehicle_airboat", "late_car", new Vector3(98000, -300, 0));
        foreach (var ride in new[] { car, late }) if (!Body(ride)) ride.Object.AddComponent<Rigidbody>().useGravity = false;
        lab.Io.StartMap();
        Physics.SyncTransforms();
        await Steps(2);
        Body(crate).linearVelocity = Body(car).linearVelocity = Vector3.right * 4f;
        await Steps(Mathf.CeilToInt(1.6f / Time.fixedDeltaTime));
        float limit = 98200f * SourceBsp.Units;
        Require(crate.Object.transform.position.x > limit + .5f, $"Crate bumped into a vehicle clip at {crate.Object.transform.position.x - limit}.");
        Require(car.Object.transform.position.x < limit, $"Vehicle drove through its clip to {car.Object.transform.position.x - limit}.");
        lab.Send(wall, "Disable");
        Body(late).linearVelocity = Vector3.right * 4f;
        await Steps(Mathf.CeilToInt(1.6f / Time.fixedDeltaTime));
        Require(late.Object.transform.position.x > limit + .5f, "Disabled clip still blocks.");
        Debug.Log("Source vehicle clips verified: crates pass, vehicles stop, disabled clips let them through.");
    }

    private static async Awaitable VerifyWeaponDissolve(GameObject player)
    {
        using var lab = new EntityLab(player, "dissolve fixture");
        var zone = lab.Box("trigger_weapon_dissolve", "dissolver", new Vector3(100000, 0, 0), "'spawnflags' '64' 'StartDisabled' '1' 'emittername' 'conduit' " +
            lab.Count("OnDissolveWeapon", "gone") + " " + lab.Count("OnChargingPhyscannon", "charging"));
        zone.Object.transform.localScale = Vector3.one * (300f * SourceBsp.Units);
        lab.Add("info_target", "'targetname' 'conduit' 'origin' '100000 0 120'");
        lab.Add("info_target", "'targetname' 'conduit' 'origin' '100000 100 120'");
        var guns = new[] { "weapon_physcannon", "weapon_smg1", "weapon_pistol" }.Select((kind, i) =>
        {
            var gun = lab.Box(kind, kind, new Vector3(100000 + i * 40, 0, 0));
            if (!Body(gun)) gun.Object.AddComponent<Rigidbody>().useGravity = false;
            return gun;
        }).ToArray();
        lab.Io.StartMap();
        await Steps(3);
        lab.Send(zone, "Enable");
        for (float until = Time.time + 8f; Time.time < until && lab.Value("charging") == 0;) await Awaitable.FixedUpdateAsync();
        Require(lab.Value("gone") == 2 && lab.Value("charging") == 1, $"{lab.Value("gone")} guns dissolved, charging {lab.Value("charging")}.");
        await Awaitable.WaitForSecondsAsync(4.2f);
        Require(guns[1].Removed && guns[2].Removed && !guns[0].Removed, "Wrong gun survived.");
        Debug.Log("Source weapon dissolver verified: two guns gone one at a time, gravity gun charged last.");
    }

    private static SourceParticleLibrary.Node Part(string function, params (string Key, object Value)[] values)
    {
        var node = new SourceParticleLibrary.Node { Name = function };
        foreach (var (key, value) in values.Append(("functionName", function))) node.Values[SourceParticleLibrary.Node.Key(key)] = value;
        return node;
    }

    private static SourceParticleLibrary.Node Recipe(int most, params (string List, SourceParticleLibrary.Node Node)[] parts)
    {
        var node = Part("", ("max_particles", (float)most));
        foreach (var group in parts.GroupBy(part => part.List)) node.Values[group.Key] = group.Select(part => part.Node).ToList();
        return node;
    }

    // the zip that rides in the bundle, on its own. no map and no game folder behind it.
    private static async Awaitable VerifyBundledEffects(GameObject player)
    {
        byte[] pack = System.IO.File.ReadAllBytes(System.IO.Path.Combine(Application.dataPath, "../SourceParticles.bytes"));
        string[] singles =
        {
            "striderbuster_attach", "striderbuster_explode_core", "striderbuster_break", "striderbuster_break_flechette",
            "hunter_muzzle_flash", "hunter_projectile_explosion_1", "blood_impact_synth_01", "blood_spurt_synth_01",
            "Weapon_Combine_Ion_Cannon", "Weapon_Combine_Ion_Cannon_Explosion", "AntlionGib", "antlion_gib_02"
        };
        string[] followers =
        {
            "striderbuster_trail", "striderbuster_attached_pulse", "hunter_flechette_trail", "hunter_flechette_trail_striderbuster",
            "blood_drip_synth_01", "Weapon_Combine_Ion_Cannon_Intake", "burning_engine_01", "env_fire_tiny", "env_fire_small", "env_fire_medium", "env_fire_large"
        };
        Require(!SourceEffects.Has("hunter_muzzle_flash") && SourceEffects.Play("hunter_muzzle_flash", Vector3.zero, Quaternion.identity) == null, "Effects played before the pack arrived.");
        var effects = SourceEffects.Install(pack, singles.Concat(followers).ToArray());
        for (float until = Time.realtimeSinceStartup + 20f; !SourceEffects.Ready && Time.realtimeSinceStartup < until;) await Awaitable.NextFrameAsync();
        Require(SourceEffects.Ready, "The pack was never read.");
        int count = SourceEffects.Store.Library.Count;
        Require(count > 800, $"The pack holds {count} effects.");
        var root = new GameObject("bundled effects");
        try
        {
            var eye = new GameObject("effect camera", typeof(Camera)).GetComponent<Camera>();
            eye.transform.SetParent(root.transform, false);
            eye.tag = "MainCamera";
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(.12f, .12f, .14f);
            eye.nearClipPlane = .01f;
            Vector3 spot = new Vector3(0f, 3000f, 0f);
            eye.transform.position = spot + new Vector3(0f, .4f, -6f);
            eye.transform.LookAt(spot);

            foreach (string name in singles)
            {
                var effect = SourceEffects.Play(name, spot, Quaternion.identity);
                Require(effect != null, name + " isn't in the pack.");
                effect.Pin(1, spot + Vector3.right * 4f, Quaternion.identity);
                int most = 0, quads = 0;
                for (float t = 0f; t < 1f; t += .02f)
                {
                    effect.Tick(.02f, eye.transform);
                    most = Mathf.Max(most, effect.Alive);
                    quads = Mathf.Max(quads, effect.Quads);
                }
                Require(most > 0 && quads > 0, $"{name} made {most} particles and {quads} quads.");
                if (name == "Weapon_Combine_Ion_Cannon")
                {
                    var fresh = SourceEffects.Play(name, spot, Quaternion.identity);
                    fresh.Pin(1, spot + Vector3.right * 4f, Quaternion.identity);
                    for (float t = 0f; t < .12f; t += .02f) fresh.Tick(.02f, eye.transform);
                    float reach = fresh.System.Particles.Max(p => p.Position.x) * SourceBsp.Units;
                    Require(reach > 3f && reach < 5.5f, $"The cannon reached {reach} of 4 meters.");
                    fresh.Stop();
                }
                effect.Stop();
            }

            foreach (string name in followers)
            {
                var owner = new GameObject(name).transform;
                owner.SetParent(root.transform, false);
                owner.position = spot;
                var effect = SourceEffects.Attach(name, owner);
                Require(effect != null, name + " isn't in the pack.");
                for (float t = 0f; t < 1f; t += .02f)
                {
                    owner.position += Vector3.right * .04f;
                    effect.Tick(.02f, eye.transform);
                }
                Require(effect.Alive > 0 && effect.Quads > 0, $"{name} made {effect.Alive} particles and {effect.Quads} quads.");
                Require((SourceBsp.World(effect.System.Points[0].Position) - owner.position).magnitude < .05f, name + " lost its owner.");
                UnityEngine.Object.Destroy(owner.gameObject);
                await Awaitable.NextFrameAsync();
                await Awaitable.NextFrameAsync();
                Require(effect.Stopped, name + " kept going without its owner.");
            }

            var victim = new GameObject("burning man", typeof(CapsuleCollider));
            victim.transform.SetParent(root.transform, false);
            victim.transform.position = spot;
            victim.GetComponent<CapsuleCollider>().height = 1.8f;
            victim.GetComponent<CapsuleCollider>().radius = .3f;
            var ears = new GameObject("hearing", typeof(SphereCollider));
            ears.transform.SetParent(victim.transform, false);
            ears.GetComponent<SphereCollider>().radius = 30f;
            ears.GetComponent<SphereCollider>().isTrigger = true;
            var old = new GameObject("old fire", typeof(ParticleSystem), typeof(Light));
            old.transform.SetParent(victim.transform, false);
            old.transform.rotation = Quaternion.Euler(70f, 20f, 0f);
            Require(SourceEffects.Burn(old, "burning_character", victim.transform), "Nobody caught fire.");
            await Awaitable.WaitForSecondsAsync(1f);
            Require(!old.GetComponent<ParticleSystemRenderer>().enabled && old.GetComponent<Light>().enabled, "The old fire kept its flames or lost its light.");
            Require(SourceEffects.Active > 0, "The fire went out.");
            float widest = 0f;
            int flames = 0;
            foreach (var view in effects.GetComponentsInChildren<MeshRenderer>().Where(item => item.enabled && item.transform.parent.name.EndsWith("burning_character")))
            {
                flames++;
                widest = Mathf.Max(widest, view.bounds.extents.x);
            }
            Require(flames > 0 && widest < 3f, $"The fire has {flames} layers and is {widest} meters wide.");

            string output = Environment.GetEnvironmentVariable("GPHYS_EFFECT_PICTURES");
            if (!string.IsNullOrEmpty(output))
                foreach (string name in singles.Concat(followers).Append("burning_character"))
                {
                    var owner = name == "burning_character" ? victim.transform : null;
                    var show = SourceEffects.Play(name, spot, Quaternion.identity);
                    if (owner) show.Follow(1, owner);
                    else if (name.Contains("Cannon")) show.Pin(1, spot + Vector3.right * 1.5f, Quaternion.identity);
                    foreach (var other in effects.GetComponentsInChildren<MeshRenderer>()) other.enabled = false;
                    float time = name.StartsWith("env_fire") || name.StartsWith("burning") ? 2.5f : name.Contains("explo") || name.Contains("break") || name.Contains("gib", StringComparison.OrdinalIgnoreCase) ? .3f : name.Contains("muzzle") ? .04f : name.Contains("Intake") || name.Contains("pulse") ? 1.1f : name.Contains("trail") ? .8f : .2f;
                    eye.transform.position = spot + new Vector3(name.Contains("Cannon") ? .75f : 0f, .5f, name.Contains("hunter") || name.Contains("blood") ? -1.5f : -3.5f);
                    eye.transform.LookAt(spot + new Vector3(name.Contains("Cannon") ? .75f : 0f, .3f, 0f));
                    var target = new RenderTexture(640, 480, 24);
                    eye.targetTexture = target;
                    for (float t = time; t > 0f; t -= .02f)
                    {
                        // unseen effects fall asleep, so somebody has to keep looking.
                        eye.Render();
                        if (name.Contains("trail")) show.Pin(0, spot + Vector3.right * (.8f - 2f * t), Quaternion.Euler(0f, 90f, 0f));
                        show.Tick(.02f, eye.transform);
                    }
                    eye.Render();
                    RenderTexture.active = target;
                    var image = new Texture2D(640, 480, TextureFormat.RGB24, false);
                    image.ReadPixels(new Rect(0, 0, 640, 480), 0, 0);
                    RenderTexture.active = null;
                    eye.targetTexture = null;
                    System.IO.Directory.CreateDirectory(output);
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(output, "pack_" + name + ".png"), image.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(image);
                    UnityEngine.Object.DestroyImmediate(target);
                    show.Stop();
                    show.System.Clear();
                    await Awaitable.NextFrameAsync();
                }
            Debug.Log($"Source bundled effects verified: {count} definitions from a {pack.Length / 1e6:0.0} MB pack, {singles.Length} one shots, {followers.Length} followers that stop with their owner, and a burning body {widest * 2f:0.0} meters wide.");
        }
        finally
        {
            UnityEngine.Object.Destroy(root);
            UnityEngine.Object.Destroy(effects.gameObject);
        }
    }

    // every effect the game ships, plus a few tiny ones where the right answer fits on a napkin.
    private static async Awaitable VerifyParticleSystems(GameObject player)
    {
        using var lab = ContentLab(player, "particle fixture", out var geometry, "ep2_outland_01.bsp");
        var library = geometry.Particles;
        Require(library.Count > 500, $"Only {library.Count} particle systems were found.");

        SourceParticleSystem Run(SourceParticleLibrary.Node recipe, float seconds, float step = .02f, Vector3 at = default)
        {
            var system = new SourceParticleSystem(library, recipe, null);
            system.SetPoint(0, at, Vector3.right, Vector3.down, Vector3.forward);
            for (int i = Mathf.RoundToInt(seconds / step); i > 0; i--) system.Simulate(step);
            return system;
        }
        var life = ("initializers", Part("Lifetime Random", ("lifetime_min", 1f), ("lifetime_max", 1f)));
        var decay = ("operators", Part("Lifespan Decay"));
        var ten = ("emitters", Part("emit_instantaneously", ("num_to_emit", 10f)));
        var burst = Run(Recipe(100, ten, life, decay), .5f);
        Require(burst.Particles.Count == 10 && !burst.Finished, $"Burst holds {burst.Particles.Count} particles.");
        for (int i = 0; i < 30; i++) burst.Simulate(.02f);
        Require(burst.Particles.Count == 0 && burst.Finished, "Burst outlived its lifespan.");
        var stream = Run(Recipe(1000, ("emitters", Part("emit_continuously", ("emission_rate", 50f))), life, decay), 3f);
        Require(Mathf.Abs(stream.Particles.Count - 50) <= 2, $"A 50 a second stream with 1 second lives holds {stream.Particles.Count}.");
        stream.Stop();
        stream.Simulate(.1f);
        Require(!stream.Finished && stream.Particles.Count > 30, "Stopping emission killed the living.");
        for (int i = 0; i < 60; i++) stream.Simulate(.02f);
        Require(stream.Finished, "A stopped stream never finished.");
        var capped = Run(Recipe(7, ten), .1f);
        Require(capped.Particles.Count == 7, "max_particles was ignored.");
        var long1 = ("initializers", Part("Lifetime Random", ("lifetime_min", 9f), ("lifetime_max", 9f)));
        var place = ("initializers", Part("Position Within Sphere Random"));
        var falling = Run(Recipe(100, ten, long1, place, ("operators", Part("Movement Basic", ("gravity", new Vector3(0, 0, -100f))))), 1f, .02f, new Vector3(0, 0, 500f));
        float fell = 500f - falling.Particles[0].Position.z;
        Require(Mathf.Abs(fell - 50f) < 2f, $"One second at 100 gravity fell {fell} units.");
        var leashed = Run(Recipe(100, ten, long1, place, ("operators", Part("Movement Basic", ("gravity", new Vector3(0, 0, -100f)))),
            ("constraints", Part("Constrain distance to control point", ("maximum distance", 20f)))), 2f);
        Require(leashed.Particles.All(p => p.Position.magnitude < 20.1f), "The leash slipped.");
        var locked = Run(Recipe(100, ten, long1, place, ("operators", Part("Movement Lock to Control Point"))), .2f);
        locked.SetPoint(0, new Vector3(300f, 0f, 0f), Vector3.right, Vector3.down, Vector3.forward);
        locked.Simulate(.02f);
        Require(Mathf.Abs(locked.Particles[0].Position.x - 300f) < 1f, $"A locked particle stayed at {locked.Particles[0].Position.x}.");
        var fading = Run(Recipe(100, ten, ("initializers", Part("Lifetime Random", ("lifetime_min", 2f), ("lifetime_max", 2f))),
            ("operators", Part("Alpha Fade and Decay", ("start_fade_out_time", 0f), ("end_fade_out_time", 1f)))), 1f);
        Require(Mathf.Abs(fading.Particles[0].Value[SourceParticleSystem.Alpha] - .5f) < .03f, "Half way through a fade isn't half.");

        int ran = 0, emitted = 0;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        foreach (var definition in library.All)
        {
            var system = new SourceParticleSystem(library, definition, null);
            for (int i = 0; i < 5; i++) system.SetPoint(i, new Vector3(i * 64f, 0f, 90000f), Vector3.right, Vector3.down, Vector3.forward);
            int peak = 0;
            for (int i = 0; i < 20; i++)
            {
                system.Simulate(.05f);
                peak = Mathf.Max(peak, system.Alive);
            }
            void Check(SourceParticleSystem part)
            {
                Require(part.Particles.Count <= part.Most, definition.Name + " went over its limit.");
                foreach (var p in part.Particles)
                    Require(float.IsFinite(p.Position.x + p.Position.y + p.Position.z + p.Value[SourceParticleSystem.Radius] + p.Value[SourceParticleSystem.Alpha]), definition.Name + " made a particle that isn't a number.");
                foreach (var child in part.Children) Check(child);
            }
            Check(system);
            ran++;
            if (peak > 0) emitted++;
            system.Clear();
            if (watch.ElapsedMilliseconds < 200) continue;
            await Awaitable.NextFrameAsync();
            watch.Restart();
        }

        var eye = new GameObject("effect camera", typeof(Camera)).GetComponent<Camera>();
        eye.transform.SetParent(lab.Root.transform, false);
        eye.tag = "MainCamera";
        eye.clearFlags = CameraClearFlags.SolidColor;
        eye.backgroundColor = new Color(.12f, .12f, .14f);
        eye.nearClipPlane = .01f;
        Vector3 spot = SourceBsp.World(new Vector3(95000, 0, 0));
        eye.transform.position = spot + new Vector3(0f, .4f, -5f);
        var far = lab.Add("info_target", "'targetname' 'far end' 'origin' '95120 0 0'");
        var switched = lab.Add("info_particle_system", "'targetname' 'fx' 'origin' '95000 0 0' 'effect_name' 'advisor_psychic_beam' 'cpoint1' 'far end' 'start_active' '0'");
        var early = lab.Add("info_particle_system", "'origin' '95000 0 0' 'effect_name' 'slime_drip_slow' 'start_active' '1'");
        lab.Io.StartMap();
        await Awaitable.NextFrameAsync();
        var fx = (SourceEntityIO.ParticleSpot)switched.Logic;
        Require(fx.Effect == null && ((SourceEntityIO.ParticleSpot)early.Logic).Effect != null, "start_active was ignored.");
        lab.Send(switched, "Start");
        await Awaitable.WaitForSecondsAsync(.7f);
        var beam = fx.Effect;
        Require(beam != null && beam.Alive > 20 && beam.Quads > 20, $"The beam has {beam?.Alive} particles and {beam?.Quads} quads.");
        float reach = beam.System.Particles.Max(p => p.Position.x) - 95000f;
        Require(reach > 60f && reach < 140f, $"The beam reaches {reach} of 120 units.");
        lab.Send(switched, "Start");
        Require(fx.Effect == beam, "A second Start began a second effect.");
        far.Object.transform.position += SourceBsp.World(new Vector3(0, 0, 200f));
        await Awaitable.WaitForSecondsAsync(.5f);
        Require(beam.System.Particles.Max(p => p.Position.z) > 100f, "The beam lost its control point.");
        lab.Send(switched, "Stop");
        await Awaitable.WaitForSecondsAsync(.6f);
        Require(beam.Finished, "The beam survived Stop.");

        string output = Environment.GetEnvironmentVariable("GPHYS_EFFECT_PICTURES");
        if (!string.IsNullOrEmpty(output))
        {
            System.IO.Directory.CreateDirectory(output);
            foreach (string line in System.IO.File.ReadAllLines(System.IO.Path.Combine(output, "list.txt")))
            {
                // name, seconds, distance
                string[] part = line.Split(' ');
                var show = lab.Io.Effect(part[0], spot, Quaternion.identity);
                if (show == null) { Debug.Log("No effect called " + part[0]); continue; }
                show.Pin(1, spot + Vector3.right * 2f, Quaternion.identity);
                eye.transform.position = spot + new Vector3(0f, .1f, -1f) * float.Parse(part[2], System.Globalization.CultureInfo.InvariantCulture);
                eye.transform.LookAt(spot);
                for (float t = float.Parse(part[1], System.Globalization.CultureInfo.InvariantCulture); t > 0f; t -= .02f) show.Tick(.02f, eye.transform);
                await Awaitable.NextFrameAsync();
                Debug.Log($"Picture of {part[0]}: {show.Alive} particles, {show.Quads} quads.");
                var target = new RenderTexture(640, 480, 24);
                eye.targetTexture = target;
                eye.Render();
                RenderTexture.active = target;
                var image = new Texture2D(640, 480, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 640, 480), 0, 0);
                RenderTexture.active = null;
                eye.targetTexture = null;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(output, part[0] + ".png"), image.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(target);
                show.System.Stop();
                show.System.Clear();
                await Awaitable.NextFrameAsync();
            }
        }
        Debug.Log($"Source particle systems verified: {library.Count} definitions, {ran} simulated, {emitted} emitted within a second, burst, stream, gravity {fell:0.0} units, leash, lock, fade, and a beam {reach:0} units long.");
    }
}
