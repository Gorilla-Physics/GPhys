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
using GPhys.Types.Maps.Source;
using UnityEngine;
using UnityEngine.Rendering;

internal static class SourceCollisionFixture
{
    internal static async Awaitable Verify(string[] mounts, Shader shader, Shader surface, Shader sky)
    {
        var bsp = SourceBsp.Read("gphys_showcase.bsp");
        using var geometry = new SourceGeometry(bsp, mounts, shader, surface, sky);
        var io = geometry.Root.AddComponent<SourceEntityIO>();
        SourceWaterFixture.Verify(bsp, geometry);
        var issues = new List<string>();
        void Check(bool ok, string reason) { if (!ok) issues.Add(reason); }
        SourceEntityIO.Actor Bind(string name)
        {
            var entity = bsp.Entities.Single(e => e.Keys.Get("targetname") == name);
            geometry.Props.TryGetValue(entity, out var obj);
            if (entity.Keys.Get("model").StartsWith("*"))
                geometry.Brushes.TryGetValue(int.Parse(entity.Keys.Get("model").Substring(1)), out obj);
            return io.Add(entity, obj);
        }
        var brush = Enumerable.Range(0, 7).Select(i => Bind("collision_brush_" + i)).ToArray();
        var prop = Enumerable.Range(0, 4).Select(i => Bind("collision_prop_" + i)).ToArray();
        SourceEntityIO.Actor Add(string keys, GameObject obj = null) =>
            io.Add(SourceBsp.ReadEntities(("{ " + keys + " }").Replace('\'', '"'))[0], obj);
        var count = Add("'classname' 'math_counter' 'targetname' 'collision_count'");
        var ladder = Add("'classname' 'func_useableladder' 'point0' '0 0 8000' 'point1' '0 0 8200' " +
            "'StartDisabled' '1' 'OnPlayerGotOnLadder' 'collision_count,Add,1,0,-1' 'OnPlayerGotOffLadder' 'collision_count,Add,10,0,-1'");
        Add("'classname' 'func_ladderendpoint' 'origin' '100 0 8000' 'targetname' 'ladder_a' 'target' 'ladder_b'");
        Add("'classname' 'func_ladderendpoint' 'origin' '100 0 8200' 'targetname' 'ladder_b' 'target' 'ladder_a'");
        io.BindLadders();
        var mount = ladder.Object.GetComponentInChildren<BoxCollider>();
        Check(mount && !mount.enabled && mount.isTrigger && Mathf.Approximately(mount.size.y, 200 * SourceBsp.Units)
            && io.Ladders.Count == 3, $"climb volumes ({io.Ladders.Count}, height {mount?.size.y:R}, enabled {mount?.enabled})");
        io.Input(ladder, "Enable", "", geometry.Root);
        Check(mount && mount.enabled, "ladder enable");
        io.LadderChanged(null, mount, geometry.Root);
        io.LadderChanged(mount, null, geometry.Root);
        Check(count.Value == 11, "ladder events");
        io.BindCollision();
        Physics.SyncTransforms();
        var debris = prop[2].Object.GetComponent<Collider>();
        var ordinary = prop[3].Object.GetComponent<Collider>();
        // CGameRules::ShouldCollide: debris still lands on plain props, only npcs, players and other debris are air to it.
        Check(debris && ordinary && !Physics.GetIgnoreCollision(debris, ordinary) && SourceCollision.Shot(debris) &&
            !SourceCollision.Blocks(debris, SourceMask.Player) && !SourceCollision.Navigation(debris), "debris group");
        bool Solid(SourceEntityIO.Actor actor) => actor.Object.GetComponentsInChildren<Collider>().Any(c => c.enabled && !c.isTrigger);
        Check(!Solid(brush[0]) && !Solid(brush[1]) && Solid(brush[2]), "brush spawn solidity");
        foreach (var actor in brush.Take(3)) io.Input(actor, "Enable", "", geometry.Root);
        Check(Solid(brush[0]) && !Solid(brush[1]) && Solid(brush[2]), "brush enable");
        foreach (var actor in brush.Take(3)) io.Input(actor, "Disable", "", geometry.Root);
        Check(!Solid(brush[0]) && !Solid(brush[1]) && Solid(brush[2]), "brush disable");
        Check(!Solid(brush[3]) && brush[3].Object.GetComponent<Collider>() is { isTrigger: true }, "passable door use volume");
        Check(Solid(brush[4]) && brush[4].Object.GetComponents<Collider>().Any(c => c.bounds.Contains(brush[4].Entity.Position)), "door origin");
        Check(!Solid(brush[5]), "solid ladder");
        Check(Solid(brush[6]), "missing physics clip");
        Check(!Solid(prop[0]) && prop[1].Object.GetComponent<BoxCollider>() && Solid(prop[3]), "prop solid types");
        Check(prop[1].Object.GetComponent<Renderer>() && prop[1].Object.GetComponent<Renderer>().shadowCastingMode == ShadowCastingMode.Off,
            "disableshadows ignored");
        void Probe(string name, int x, int y, int z, bool player, bool npc, bool physics, bool ray)
        {
            var pos = SourceBsp.World(new Vector3(x, y, z));
            var hits = Physics.RaycastAll(pos + Vector3.up * .4f, Vector3.down, .8f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.transform.IsChildOf(geometry.Root.transform)).Select(h => h.collider).ToArray();
            Check(hits.Any(c => SourceCollision.Blocks(c, SourceMask.Player)) == player, name + " player");
            Check(Physics.RaycastAll(pos + Vector3.up * .4f, Vector3.down, .8f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore).Any(h => h.transform.IsChildOf(geometry.Root.transform)) == player, name + " locomotion");
            Check(hits.Any(SourceCollision.Navigation) == npc, name + " npc");
            Check(hits.Any(c => !Physics.GetIgnoreCollision(c, ordinary)) == physics, name + " physics");
            Check(hits.Any(SourceCollision.Shot) == ray, name + " ray");
        }
        Probe("playerclip", -2880, 1672, 96, true, false, false, false);
        Probe("monsterclip", -2736, 1672, 96, false, true, false, false);
        Probe("clip", -2592, 1672, 96, true, true, false, false);
        Probe("grate", -2448, 1672, 96, true, true, true, false);
        Probe("window", -2304, 1672, 96, true, true, true, true);
        Probe("func_detail", -2160, 1672, 96, true, true, true, true);
        Probe("disp 2", -832, 1664, 72, true, true, false, true);
        Probe("disp 4", -672, 1664, 72, false, false, true, true);
        Probe("disp 8", -512, 1664, 72, true, true, true, false);
        Probe("disp 14", -352, 1664, 72, false, false, false, false);
        Probe("ladder grate", -1296, 1672, 96, true, true, true, false);
        Probe("physics clip", -1152, 1672, 96, false, false, true, false);
        Probe("door gap", -1420, 1720, 96, false, false, false, false);
        GameObject Box(string name, float y)
        {
            var box = new GameObject(name);
            box.transform.SetParent(geometry.Root.transform);
            box.transform.position = Vector3.up * y;
            box.AddComponent<BoxCollider>().size = Vector3.one * .5f;
            box.AddComponent<Rigidbody>().isKinematic = true;
            return box;
        }
        var door = Add("'classname' 'func_door' 'wait' '1' 'movedir' '0 -1 0' 'movedistance' '100' " +
            "'OnBlockedOpening' 'collision_count,Add,100,0,-1' 'OnUnblockedOpening' 'collision_count,Add,1000,0,-1'", Box("door", 210));
        var blocker = Box("blocker", 210.6f);
        Physics.SyncTransforms();
        io.Input(door, "Open", "", geometry.Root);
        await Awaitable.WaitForSecondsAsync(.5f);
        Check(!door.Open && count.Value == 1111 && Vector3.Distance(door.Object.transform.localPosition, door.Home) < .01f,
            $"blocked door reversal ({count.Value}, {door.Open}, {door.Object.transform.position})");
        blocker.SetActive(false);
        io.Input(door, "Open", "", geometry.Root);
        await Awaitable.WaitForSecondsAsync(.3f);
        Check(door.Open && door.Object.transform.position.y > 210.2f, "unblocked door failed to move");
        if (issues.Count != 0) throw new InvalidOperationException("collision failures: " + string.Join(", ", issues));
        Debug.Log("Source collisions verified: clips, grate, glass, detail, displacements, brush solidity, door origin, gap and blocker, ladders and props.");
    }
}
