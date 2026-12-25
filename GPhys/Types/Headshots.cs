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

using System.Linq;
using GPhys.Abstracts;
using GPhys.Types.Objects;
using GPhys.Types.Objects.RaceX.PitFamily;
using GPhys.Types.Objects.RaceX.ShockFamily;
using GPhys.Types.Objects.RaceX.ShockFamily.Heavy;
using GPhys.Types.Studio;
using UnityEngine;

namespace GPhys.Types
{
    // sk_npc_head / sk_monster_head. only things whose real model has a head hitbox get one, so no bullsquids or antlions.
    internal static class Headshots
    {
        private const float HU = HL2Props.HU, Helmet = 20f;

        // what the shot should do. npcs that take their helmet's 20 off themselves get it handed back first,
        // because valve takes it off before the head triples it.
        internal static float Scale(GNPC npc, float damage, Vector3 point, Vector3 direction, bool npcTakesHelmetOff = true)
        {
            if (!npc || damage <= 0f || npc is BaseZombie) return damage; // zombies do their own.
            float times = npc is CombineSoldier ? 2f : BaseZombie.sk_npc_head.GetFloat();
            if (npc is HGrunt grunt && grunt.HelmetHit(point) || npc is Barney barney && barney.HelmetHit(point))
                return Mathf.Max(.01f, damage - Helmet) * times + (npcTakesHelmetOff ? Helmet : 0f);
            if (npc is AGrunt alien && alien.IsArmoredHit(point)) return damage;
            return HitHead(npc, point, direction) ? damage * times : damage;
        }

        private static bool HitHead(GNPC npc, Vector3 point, Vector3 direction)
        {
            direction = direction.sqrMagnitude > .0001f ? direction.normalized : npc.transform.position - point;
            if (npc is GActor actor) return actor.Body && HitHead(actor.Body.Rig, point, direction);
            if (!Head(npc, out float forward, out float up, out float radius)) return false;
            var bone = npc.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name is "Bip01 Head" or "Bip02 Head") ??
                (npc is Voltigore or ClassicVortigore ? npc.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Bone41") : null);
            if (!bone) return false;
            Vector3 centre = bone.position + (npc.transform.forward * forward + npc.transform.up * up) * HU;
            // the hull gets hit before the skull does, so follow the shot in a little.
            float along = Mathf.Clamp(Vector3.Dot(centre - point, direction), 0f, .5f);
            return (point + direction * along - centre).sqrMagnitude <= radius * HU * (radius * HU);
        }

        // the head box off each half-life model, standing in its idle: how far from the bone, and how big.
        private static bool Head(GNPC npc, out float forward, out float up, out float radius)
        {
            (forward, up, radius) = npc switch
            {
                Barney => (5.5f, 1.6f, 3.4f),
                Scientist or ClassicScientist => (2f, 4.7f, 5f),
                HGrunt or HumanGrunt => (4.3f, 1.5f, 4.3f),
                Hassasin => (1.7f, 3.9f, 3.9f),
                RetroZombie => (1.9f, 2.3f, 6.8f),
                AGrunt or AlienGrunt => (11.8f, 1.2f, 6.6f),
                RetroISlave => (5.4f, -2.7f, 7.1f),
                PitDrone or ClassicPitdrone => (6f, -4f, 7.7f),
                ShockTrooper or ClassicShockTrooper => (2.6f, -5.2f, 8.8f),
                Voltigore or ClassicVortigore { vortigoreType: ClassicVortigore.VortigoreType.Adult } => (1.7f, -.1f, 6.7f),
                _ => (0f, 0f, 0f)
            };
            return radius > 0f;
        }

        // whichever hitbox the shot gets to first.
        private static bool HitHead(StudioRig rig, Vector3 point, Vector3 direction)
        {
            if (!rig) return false;
            int group = 0;
            float nearest = 1f;
            foreach (var box in rig.Face.Hitboxes)
            {
                var bone = rig.Bones[box.bone];
                var bounds = new Bounds();
                bounds.SetMinMax(box.min, box.max);
                Vector3 from = bone.InverseTransformPoint(point - direction * .1f);
                Vector3 to = bone.InverseTransformPoint(point + direction);
                var ray = new Ray(from, to - from);
                if (!bounds.IntersectRay(ray, out float distance)) continue;
                distance = Mathf.Max(0f, distance) / Mathf.Max(.0001f, (to - from).magnitude);
                if (distance >= nearest) continue;
                nearest = distance;
                group = box.group;
            }
            return group == 1;
        }
    }
}
