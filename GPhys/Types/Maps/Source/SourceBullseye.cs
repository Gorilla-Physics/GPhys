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

using System.Collections;
using System.Linq;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        internal static bool IsBullseyeKind(string kind) => kind is "npc_bullseye" or "bullseye_strider_focus";

        // npc_strider.cpp:65 registers bullseye_strider_focus as a second classname for CNPC_Bullseye.
        internal static bool IsNpcKind(string kind) => kind.StartsWith("npc_", System.StringComparison.Ordinal) ||
            kind == "bullseye_strider_focus" || IsMineKind(kind);

        // npc_bullseye.cpp:84,115: sk_bullseye_health and the constructor default are 0, maps set health.
        private static void ConfigureBullseye(Actor actor)
        {
            float health = actor.Entity.Keys.Number("health", 0f);
            actor.Npc.maxHealth = health;
            actor.Npc.SetHealth(health);
        }

        // npc_bullseye.cpp:97,465: the SDK registers the inputs as InputTargeted and InputReleased.
        private bool BullseyeInput(Actor actor, string input, GameObject activator)
        {
            if (!IsBullseyeKind(actor.Entity.Kind)) return false;
            if (input is "targeted" or "inputtargeted")
            {
                Fire(actor, "OnTargeted", activator);
                return true;
            }
            if (input is "released" or "inputreleased")
            {
                Fire(actor, "OnReleased", activator);
                return true;
            }
            return false;
        }

        // npc_bullseye.cpp:353: minangle is a full cone angle in degrees, mindist is in hammer units.
        private static bool BullseyeAllowsEnemy(Actor bullseye, GNPC enemy)
        {
            if (enemy == null) return true;
            var keys = bullseye.Entity.Keys;
            Transform pose = bullseye.Npc.transform;
            float halfAngle = keys.Number("minangle", 360f) * Mathf.Deg2Rad * .5f;
            if (Mathf.Abs(Mathf.Cos(halfAngle) + 1f) > .01f)
            {
                Vector3 to = enemy.WorldSpaceCenter() - pose.position;
                to.y = 0f;
                to = to.sqrMagnitude > 0f ? to.normalized : Vector3.zero;
                Vector3 facing = pose.forward;
                facing.y = 0f;
                facing = facing.sqrMagnitude > 0f ? facing.normalized : Vector3.zero;
                if (Vector3.Dot(to, facing) <= Mathf.Cos(halfAngle)) return false;
            }
            float minDist = keys.Number("mindist", 0f);
            if (minDist > 0f)
            {
                Vector3 delta = pose.position - enemy.transform.position;
                delta.y = 0f;
                float range = minDist * SourceBsp.Units;
                if (delta.sqrMagnitude < range * range) return false;
            }
            return true;
        }

        private void BindBullseye(Actor actor)
        {
            actor.Npc.OnDeath += _ => RetireBullseye(actor);
        }

        // npc_bullseye.cpp:227: a bullseye on a combine ball explodes it, otherwise it is removed after 0.1 s.
        private void RetireBullseye(Actor actor)
        {
            if (actor == null || actor.Removed) return;
            StartCoroutine(RetireBullseyeRoutine(actor));
        }

        private Actor ParentActor(Actor actor)
        {
            string parentName = actor.Entity.Keys.Get("parentname");
            if (parentName.Length != 0 && Find(parentName) is { } named) return named;
            Transform pose = actor.Object ? actor.Object.transform : null;
            Transform parent = pose ? pose.parent : null;
            return parent && parent != transform ? actors.FirstOrDefault(other => other.Object == parent) : null;
        }

        private IEnumerator RetireBullseyeRoutine(Actor actor)
        {
            if (ParentActor(actor) is { } parent && parent.Entity.Kind == "prop_combine_ball")
            {
                yield return null;
                if (!parent.Removed) Input(parent, "Explode", "", actor.Npc ? actor.Npc.gameObject : actor.Object);
                if (actor.Removed) yield break;
                Reparent(actor, transform);
                RemoveActor(actor, null);
                yield break;
            }
            yield return new WaitForSeconds(.1f);
            if (actor != null && !actor.Removed) RemoveActor(actor, null);
        }
    }
}
