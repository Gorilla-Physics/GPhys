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
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        // server/filters.cpp:424-451,467-615. nonmatching names bypass the proximity and squad tests.
        private bool EnemyFilter(Actor filter, Actor caller, GameObject target, Actor other, bool player, bool invert)
        {
            var origin = MapActorTransform(caller);
            if (!origin || !target) return false;
            var current = caller.Npc ? EnemyOf(caller.Npc) : null;
            bool acquired = current && (current == target.transform || other?.Npc && current == other.Npc.transform);
            if (filter.Entity.HasFlag(1) && acquired) return true;
            var keys = filter.Entity.Keys;
            string name = keys.Get("filtername");
            if (name.Length != 0)
            {
                bool matches = (player && name.Equals("!player", StringComparison.OrdinalIgnoreCase)) ||
                    other != null && (name.Equals(other.Entity.Keys.Get("targetname"), StringComparison.OrdinalIgnoreCase) ||
                        name.Equals(other.Entity.Kind, StringComparison.OrdinalIgnoreCase));
                if (matches == invert) return true;
            }

            float inner = keys.Number("filter_radius");
            if (inner > 0)
            {
                float outer = keys.Number("filter_outer_radius");
                if (outer == 0) outer = inner * (invert ? .5f : 2f);
                float close = Mathf.Min(inner, outer), far = Mathf.Max(inner, outer);
                float range = (acquired == invert ? close : far) * SourceBsp.Units;
                if (((origin.position - target.transform.position).sqrMagnitude <= range * range) == invert) return false;
            }

            int max = (int)keys.Number("filter_max_per_enemy");
            if (max <= 0 || !caller.Npc || caller.Npc.currentSquad == null) return true;
            int count = 0;
            foreach (var member in caller.Npc.currentSquad.SquadMembers)
            {
                var npc = member.NPC;
                if (npc && npc != caller.Npc && !npc.IsDead && EnemyOf(npc) == target.transform && ++count >= max) return invert;
            }
            return !invert;
        }
    }
}
