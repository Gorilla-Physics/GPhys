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
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private static SourceEntityIO antlionMap;
        private readonly List<Actor> bugbaitSensors = new(), antlionRepellants = new();

        private void BindAntlionPoint(Actor actor)
        {
            switch (actor.Entity.Kind)
            {
                case "point_bugbait":
                    actor.Enabled = actor.Entity.Keys.Number("Enabled") != 0;
                    bugbaitSensors.Add(actor);
                    break;
                case "point_antlion_repellant":
                    antlionRepellants.Add(actor);
                    break;
                default: return;
            }
            antlionMap = this;
        }

        private bool AntlionPointInput(Actor actor, string input)
        {
            if (actor.Entity.Kind is not ("point_bugbait" or "point_antlion_repellant")) return false;
            switch (input)
            {
                case "enable": actor.Enabled = true; return true;
                case "disable": actor.Enabled = false; return true;
                case "toggle" when actor.Entity.Kind == "point_bugbait":
                    actor.Enabled = !actor.Enabled; return true;
                default: return false;
            }
        }

        // grenade_bugbait.cpp:250-279 and grenade_bugbait.h:23-25,42-78.
        internal static bool NotifyBugbait(Vector3 position, GameObject owner, bool squeezed)
        {
            return antlionMap && antlionMap.BugbaitImpact(position, owner, squeezed);
        }

        private bool BugbaitImpact(Vector3 position, GameObject owner, bool squeezed)
        {
            bool suppress = false;
            int count = bugbaitSensors.Count;
            for (int i = 0; i < count; i++)
            {
                var actor = bugbaitSensors[i];
                if (!actor.Object || actor.Removed || actor.TemplateOnly || !actor.Enabled ||
                    actor.Entity.HasFlag(squeezed ? 4u : 2u)) continue;
                float radius = actor.Entity.Keys.Number("radius");
                float range = (radius == 0 ? 512 : radius) * SourceBsp.Units;
                if (range <= 0 || (position - actor.Object.transform.position).sqrMagnitude >= range * range) continue;
                Fire(actor, "OnBaited", owner);
                suppress |= actor.Entity.HasFlag(1);
            }
            return suppress;
        }

        // npc_antlion.cpp:4450-4526; used for movement goals and leap destinations.
        internal static bool AntlionGoalAllowed(Vector3 position)
        {
            if (!antlionMap) return true;
            foreach (var actor in antlionMap.antlionRepellants)
            {
                if (!actor.Object || actor.Removed || actor.TemplateOnly || !actor.Enabled) continue;
                float range = actor.Entity.Keys.Number("repelradius") * SourceBsp.Units;
                if (range > 0 && (position - actor.Object.transform.position).sqrMagnitude <= range * range) return false;
            }
            return true;
        }
    }
}
