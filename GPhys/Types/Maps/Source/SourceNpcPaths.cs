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

using System.Collections.Generic;
using System.Globalization;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        internal void BindPathCorners()
        {
            foreach (var actor in actors)
            {
                if (!actor.Object || actor.Removed) continue;
                var keys = actor.Entity.Keys;
                if (actor.Entity.Kind is "path_corner" or "path_corner_crash")
                {
                    if (actor.Object.TryGetComponent<PathCorner>(out _)) continue;
                    var corner = actor.Entity.Kind == "path_corner_crash" ? actor.Object.AddComponent<PathCornerCrash>()
                        : actor.Object.AddComponent<PathCorner>();
                    corner.Wait = keys.Number("wait");
                    corner.Speed = keys.Number("speed") * SourceBsp.Units;
                    corner.Activity = keys.Get("activity").ToUpperInvariant();
                    corner.SetParam("NoCrouch", keys.Number("nocrouch") != 0);
                    corner.SetParam("ForceCrouch", keys.Number("forcecrouch") != 0);
                    corner.m_OnPass.AddListener(() => Fire(actor, "OnPass", corner.PassingEntity ? corner.PassingEntity : actor.Object));
                }
                else if (actor.Entity.Kind == "path_track")
                {
                    if (actor.Object.TryGetComponent<PathTrack>(out _)) continue;
                    var track = actor.Object.AddComponent<PathTrack>();
                    track.Speed = keys.Number("speed") * SourceBsp.Units;
                    track.Flags = (int)actor.Entity.SpawnFlags;
                    track.m_flRadius = keys.Number("radius") * SourceBsp.Units;
                    track.m_altName = keys.Get("altpath");
                    track.m_eOrientationType = (TrackOrientationType)(int)keys.Number("orientationtype");
                    track.m_OnPass.AddListener(() => Fire(actor, "OnPass", track.PassingEntity ? track.PassingEntity : actor.Object));
                    track.m_OnTeleport.AddListener(() => Fire(actor, "OnTeleport", actor.Object));
                }
            }
            BindStriderNodes();
            foreach (var actor in actors)
            {
                if (!actor.Object || actor.Removed || actor.Entity.Kind is not ("path_corner" or "path_corner_crash" or "path_track")) continue;
                var next = Find(actor.Entity.Keys.Get("target"));
                if (actor.Object.TryGetComponent<PathCorner>(out var corner))
                    corner.SetNextPathCorner(next?.Object.GetComponent<PathCorner>());
                else if (actor.Object.TryGetComponent<PathTrack>(out var track))
                {
                    track.m_pnext = next?.Object.GetComponent<PathTrack>();
                    track.m_paltpath = Find(track.m_altName)?.Object.GetComponent<PathTrack>();
                    track.Link();
                }
            }
        }

        // SetTargetPath takes a strider node as happily as a corner, and TargetNode is what chains them.
        private void BindStriderNodes()
        {
            var nodes = new Dictionary<int, PathCorner>();
            foreach (var actor in actors)
                if (actor.Object && !actor.Removed && SourceStriderGraph.IsNode(actor.Entity))
                    nodes[(int)actor.Entity.Keys.Number("nodeid", -1)] = actor.Object.TryGetComponent<PathCorner>(out var old)
                        ? old : actor.Object.AddComponent<PathCorner>();
            foreach (var actor in actors)
                if (actor.Object && !actor.Removed && SourceStriderGraph.IsNode(actor.Entity) &&
                    nodes.TryGetValue((int)actor.Entity.Keys.Number("TargetNode", -1), out var next))
                    actor.Object.GetComponent<PathCorner>().SetNextPathCorner(next);
        }

        private NpcPath EnsurePath(Actor actor)
        {
            if (actor.Path != null) return actor.Path;
            var mode = actor.Entity.Kind switch
            {
                "npc_strider" => NpcPath.Movement.Strider,
                "npc_helicopter" or "npc_combinegunship" or "npc_combinedropship" => NpcPath.Movement.Track,
                "npc_manhack" or "npc_cscanner" or "npc_clawscanner" or "npc_crow" or "npc_pigeon" or "npc_seagull" => NpcPath.Movement.Fly,
                _ => NpcPath.Movement.Ground
            };
            float tolerance = mode switch
            {
                NpcPath.Movement.Track => 128,
                NpcPath.Movement.Strider => 64,
                NpcPath.Movement.Fly when actor.Entity.Kind == "npc_manhack" => 64,
                NpcPath.Movement.Fly => 32,
                _ => 16
            };
            actor.Path = new NpcPath(actor.Npc.gameObject, mode, tolerance * SourceBsp.Units,
                actor.Entity.Keys.Number("InitialSpeed") * SourceBsp.Units);
            if (mode == NpcPath.Movement.Strider)
            {
                var strider = actor.Npc.transform;
                actor.Path.Router = (to, roam) => StriderRoute(strider, to, roam);
            }
            SourceGameHooks.SetPath(actor.Npc, actor.Path);
            return actor.Path;
        }

        private void FollowMapPath(Actor actor, Actor goal, bool run, Actor schedule = null, bool specific = true)
        {
            if (!actor.Npc || goal == null || goal.Removed || !goal.Object) return;
            if (goal.Object.TryGetComponent<PathCorner>(out var corner))
                EnsurePath(actor).Follow(corner, run);
            else if (goal.Object.TryGetComponent<PathTrack>(out var track))
                EnsurePath(actor).SetTrack(track, specific);
            else return;
            actor.PathSchedule = schedule;
        }

        private bool PathInput(Actor actor, string input, string parameter, GameObject activator)
        {
            if (actor.Entity.Kind is "path_corner" or "path_corner_crash" or "path_track")
            {
                if (input == "inpass") { Fire(actor, "OnPass", activator); return true; }
                if (actor.Entity.Kind != "path_track")
                {
                    if (input != "setnextpathcorner") return false;
                    actor.Entity.Keys["target"] = parameter;
                    if (actor.Object.TryGetComponent<PathCorner>(out var corner))
                        corner.SetNextPathCorner(Find(parameter)?.Object.GetComponent<PathCorner>());
                    return true;
                }
                if (!actor.Object.TryGetComponent<PathTrack>(out var track)) return false;
                switch (input)
                {
                    case "inteleport": Fire(actor, "OnTeleport", activator); return true;
                    case "enablealternatepath": track.EnableAlternatePath(); return true;
                    case "disablealternatepath": track.DisableAlternatePath(); return true;
                    case "togglealternatepath": track.ToggleAlternatePath(); return true;
                    case "enablepath": track.EnablePath(); return true;
                    case "disablepath": track.DisablePath(); return true;
                    case "togglepath": track.TogglePath(); return true;
                    default: return false;
                }
            }
            if (!actor.Npc) return false;
            switch (input)
            {
                case "gotopathcorner": case "settargetpath": case "settrack":
                case "flytopathtrack": case "flytospecifictrackviapath":
                    FollowMapPath(actor, Find(parameter), false, specific: input != "settrack");
                    return true;
                case "cleartargetpath": actor.Path?.Clear(); return true;
            }
            if (actor.Entity.Kind is not ("npc_helicopter" or "npc_combinegunship" or "npc_combinedropship")) return false;
            switch (input)
            {
                case "startbreakablemovement": EnsurePath(actor).Breakable = true; return true;
                case "stopbreakablemovement": EnsurePath(actor).Breakable = false; return true;
                case "startpatrolbreakable": EnsurePath(actor).Breakable = true; goto case "startpatrol";
                case "startpatrol": EnsurePath(actor).Patrol = true; return true;
                case "stoppatrol": EnsurePath(actor).Patrol = false; return true;
                case "choosenearestpathpoint": EnsurePath(actor).Farthest = false; return true;
                case "choosefarthestpathpoint": EnsurePath(actor).Farthest = true; return true;
                case "inputstartleading": case "startleading":
                    if (!float.TryParse(parameter, NumberStyles.Float, CultureInfo.InvariantCulture, out float distance)) return false;
                    var path = EnsurePath(actor);
                    path.Patrol = false;
                    path.Leading = true;
                    path.LeadDistance = distance * SourceBsp.Units;
                    return true;
                case "inputstopleading": case "stopleading": EnsurePath(actor).Leading = false; return true;
                default: return false;
            }
        }
    }
}
