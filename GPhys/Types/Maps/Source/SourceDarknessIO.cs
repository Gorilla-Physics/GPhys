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
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private readonly List<Actor> darknessLights = new();
        private readonly RaycastHit[] darknessHits = new RaycastHit[32];

        private void BindDarknessPoint(Actor actor)
        {
            if (actor.Entity.Kind == "info_darknessmode_lightsource") darknessLights.Add(actor);
        }

        private void BindDarknessSight()
        {
            if (darknessLights.Count > 0 || actors.Exists(actor =>
                actor.Entity.Kind == "env_global" && actor.Entity.Keys.Get("globalstate") == "ep_alyx_darknessmode"))
                SourceDarknessSight.Visible = DarknessSight;
        }

        private bool DarknessSight(GNPC observer, Transform target)
        {
            if (!observer || !npcActors.ContainsKey(observer) || globals.GetValueOrDefault("ep_alyx_darknessmode") != 1) return true;
            if (!target) return false;
            var npc = target.GetComponentInParent<GNPC>();
            Vector3 at = npc ? npc.WorldSpaceCenter() : target.position;
            var player = GNPC.GlobalGorillaTransform;
            if (player && player != target && SourceGameHooks.PlayerFlashlightOn)
            {
                Vector3 delta = at - player.position;
                if (delta.sqrMagnitude < 24 * 24 && Vector3.Dot(player.forward, delta.normalized) >= .93f &&
                    DarknessRayClear(player.position, at, player, target)) return true;
            }
            return DarknessLightVisible(observer.EyePosition(), at, observer.transform, target);
        }

        // info_darknessmode_lightsource.cpp:191-304. directly lit targets and silhouettes against a light.
        internal bool DarknessLightVisible(Vector3 eye, Vector3 target, Transform observer = null, Transform subject = null)
        {
            foreach (var actor in darknessLights)
            {
                if (!actor.Enabled || actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                var source = actor.Object.transform;
                float radius = actor.Entity.Keys.Number("LightRadius") * SourceBsp.Units;
                if (radius <= 0) continue;
                Vector3 center = source.position;
                if ((target - center).sqrMagnitude < radius * radius)
                {
                    if (DarknessRayClear(target, center, subject, observer, source)) return true;
                    continue;
                }
                Vector3 delta = target - eye;
                float targetDistance = delta.magnitude;
                if (targetDistance <= .001f || targetDistance >= (center - eye).magnitude) continue;
                Vector3 direction = delta / targetDistance;
                float along = Vector3.Dot(center - eye, direction);
                float discriminant = radius * radius - ((center - eye) - direction * along).sqrMagnitude;
                if (along <= 0 || discriminant < 0) continue;
                float surface = along - Mathf.Sqrt(discriminant);
                if (surface >= targetDistance && DarknessRayClear(eye, eye + direction * surface, observer, subject, source)) return true;
            }
            return false;
        }

        private bool DarknessRayClear(Vector3 from, Vector3 to, Transform first, Transform second, Transform source = null)
        {
            Vector3 delta = to - from;
            int count = Physics.RaycastNonAlloc(from, delta.normalized, darknessHits, delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = darknessHits[i].transform;
                if (IsEntity(hit, first) || IsEntity(hit, second) || IsEntity(hit, source)) continue;
                return false;
            }
            return true;
        }

        private static bool IsEntity(Transform hit, Transform entity) =>
            entity && (hit == entity || hit.IsChildOf(entity) || entity.IsChildOf(hit));
    }
}
