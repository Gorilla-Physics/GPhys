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
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private readonly HashSet<Actor> movingProps = new();

        private static bool IsAnimatedProp(Actor actor) => actor.Entity.Kind is "prop_dynamic" or "prop_dynamic_override";

        // server/props.cpp CDynamicProp. doors, gates and elevators are all just props that somebody told to open.
        private SourceRig PropRig(Actor actor)
        {
            if (actor.Removed || !actor.Object || visualGeometry == null || actor.Object.GetComponentInChildren<Animator>()) return null;
            var keys = actor.Entity.Keys;
            var rig = visualGeometry.Rig(actor.Object, keys.Get("model"), (int)keys.Number("skin"));
            if (!rig || !movingProps.Add(actor)) return rig;
            visualGeometry.FollowBones(actor.Object, rig);
            rig.Finished += _ =>
            {
                if (actor.Removed) return;
                Fire(actor, "OnAnimationDone", actor.Object);
                string rest = keys.Get("DefaultAnim");
                if (!actor.Removed && !rig.Playing && rest.Length > 0) AnimateProp(actor, rest);
            };
            return rig;
        }

        private bool AnimateProp(Actor actor, string sequence, bool announce = true)
        {
            var rig = PropRig(actor);
            if (!rig) return false;
            if (!rig.Play(sequence))
            {
                Log.Chatty($"[source] {actor.Entity.Keys.Get("model")} never learned {sequence}");
                return false;
            }
            if (announce) Fire(actor, "OnAnimationBegun", actor.Object);
            return true;
        }

        private bool PropAnimationInput(Actor actor, string input, string parameter)
        {
            if (!IsAnimatedProp(actor)) return false;
            switch (input)
            {
                case "setanimation": return AnimateProp(actor, parameter);
                case "setdefaultanimation": actor.Entity.Keys["DefaultAnim"] = parameter; return true;
                default: return false;
            }
        }

        // every piece of the thing, not just whichever collider unity hands over first.
        private static void SetCollision(Actor actor, bool on)
        {
            foreach (var collider in actor.Object.GetComponentsInChildren<Collider>(true))
                if (collider.gameObject == actor.Object || collider.name == SourcePropModels.BoneHull &&
                    collider.GetComponentInParent<SourceRig>(true) is { } rig && rig.gameObject == actor.Object) collider.enabled = on;
        }
    }
}
