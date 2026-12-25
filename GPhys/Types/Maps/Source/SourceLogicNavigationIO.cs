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
using UnityEngine.AI;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceNavIgnore : MonoBehaviour
    {
        private readonly List<NavMeshObstacle> disabled = new();
        internal bool Ignored { get; private set; }
        internal static bool Blocks(Collider collider)
        {
            var state = collider.GetComponentInParent<SourceNavIgnore>();
            return !state || !state.Ignored;
        }

        internal void Apply(bool ignore)
        {
            if (Ignored == ignore) return;
            Ignored = ignore;
            if (ignore)
            {
                foreach (var obstacle in GetComponentsInChildren<NavMeshObstacle>(true))
                {
                    if (!obstacle.enabled) continue;
                    disabled.Add(obstacle);
                    obstacle.enabled = false;
                }
            }
            else
            {
                foreach (var obstacle in disabled)
                    if (obstacle) obstacle.enabled = true;
                disabled.Clear();
            }
        }
    }

    internal sealed partial class SourceEntityIO
    {
        private readonly HashSet<Actor> navigationControllers = new();

        // logic_navigation.cpp:79-141. activation can happen before the map's navmesh bake.
        private void ActivateLogicNavigation(IEnumerable<Actor> group)
        {
            foreach (var actor in group)
            {
                if (actor.Entity.Kind != "logic_navigation" || actor.TemplateOnly || actor.Removed ||
                    !actor.Entity.HasFlag(1) || navigationControllers.Contains(actor)) continue;
                SetNavigationIgnore(actor, true);
            }
        }

        private void ApplyNewNavigationTarget(Actor actor)
        {
            if (actor.TemplateOnly || actor.Removed) return;
            var name = actor.Entity.Keys.Get("targetname");
            foreach (var controller in navigationControllers)
                if (!controller.Removed && Match(controller.Entity.Keys.Get("target"), name)) SetNavigationTarget(actor, true);
        }

        // logic_navigation.cpp:143-181. turning off clears the target bit. removing the controller leaves it as-is.
        private bool LogicNavigationInput(Actor actor, string input)
        {
            if (actor.Entity.Kind != "logic_navigation" || input is not ("turnon" or "turnoff" or "toggle")) return false;
            SetNavigationIgnore(actor, input == "turnon" || input == "toggle" && !navigationControllers.Contains(actor));
            return true;
        }

        private void SetNavigationIgnore(Actor controller, bool on)
        {
            if (!controller.Entity.Keys.Get("navprop").Equals("Ignore", StringComparison.OrdinalIgnoreCase)) return;
            string target = controller.Entity.Keys.Get("target");
            if (target.Length == 0) return;
            bool changed = on ? navigationControllers.Add(controller) : navigationControllers.Remove(controller);
            if (!changed) return;
            foreach (var actor in actors)
                if (!actor.TemplateOnly && !actor.Removed && Match(target, actor.Entity.Keys.Get("targetname")))
                    SetNavigationTarget(actor, on);
        }

        private static void SetNavigationTarget(Actor actor, bool ignore)
        {
            if (!actor.Object) return;
            if (!actor.Object.TryGetComponent<SourceNavIgnore>(out var state))
            {
                if (!ignore) return;
                state = actor.Object.AddComponent<SourceNavIgnore>();
            }
            state.Apply(ignore);
        }
    }
}
