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
    [Flags]
    internal enum SourceMask { None = 0, Player = 1, Npc = 2, Physics = 4, Shot = 8, All = 15 }

    internal sealed class SourceCollision : MonoBehaviour
    {
        internal const int PlayerClip = 0x10000, MonsterClip = 0x20000, Ladder = 0x20000000, Grate = 8, Debris = 0x4000000;
        private const int IgnoreRaycast = 2;
        private const int Solid = 1 | 2 | 0x4000 | 0x2000000;
        private static int active;
        internal static bool Active => active > 0;
        private void OnEnable() => active++;
        private void OnDisable() => active--;
        internal SourceMask Mask { get; private set; }
        internal bool DebrisGroup { get; private set; }
        internal bool VehiclesOnly { get; private set; }
        internal string FilterName;

        internal static SourceMask Contents(int contents, int displacement = 0)
        {
            SourceMask mask = SourceMask.None;
            if ((contents & (Solid | Grate | PlayerClip)) != 0) mask |= SourceMask.Player;
            if ((contents & (Solid | Grate | MonsterClip)) != 0) mask |= SourceMask.Npc;
            if ((contents & (Solid | Grate)) != 0) mask |= SourceMask.Physics;
            if ((contents & (Solid | Debris | 0x40000000)) != 0) mask |= SourceMask.Shot;
            if ((displacement & 2) != 0) mask &= ~SourceMask.Physics;
            if ((displacement & 4) != 0) mask &= ~(SourceMask.Player | SourceMask.Npc);
            if ((displacement & 8) != 0) mask &= ~SourceMask.Shot;
            return mask;
        }

        internal static void Set(GameObject obj, SourceMask mask, bool debris = false)
        {
            if (mask == SourceMask.All) return;
            if (!obj.TryGetComponent<SourceCollision>(out var rule)) rule = obj.AddComponent<SourceCollision>();
            rule.Mask = mask;
            rule.DebrisGroup = debris;
            // keep non-player surfaces out of gorilla's default locomotion casts.
            if ((mask & SourceMask.Player) == 0) obj.layer = IgnoreRaycast;
        }

        // nobody but the buggy bumps into these. SourceVehicleClips sorts the contacts out.
        internal static void SetVehicleClip(GameObject obj)
        {
            Set(obj, SourceMask.None);
            obj.GetComponent<SourceCollision>().VehiclesOnly = true;
        }

        internal static bool Blocks(Collider collider, SourceMask mask) =>
            !collider.TryGetComponent<SourceCollision>(out var rule) || (rule.Mask & mask) != 0;

        internal static bool Navigation(Collider collider)
        {
            return SourceNavIgnore.Blocks(collider) && (collider.TryGetComponent<SourceCollision>(out var rule)
                ? (rule.Mask & SourceMask.Npc) != 0 : collider.gameObject.layer != IgnoreRaycast);
        }

        internal static bool Shot(Collider collider) => collider.TryGetComponent<SourceCollision>(out var rule)
            ? (rule.Mask & SourceMask.Shot) != 0 : collider.gameObject.layer != IgnoreRaycast;

        internal static void ConfigureProp(GameObject obj, SourceBsp.Entity entity)
        {
            if (entity.Keys.Number("disableshadows") != 0) DisableShadows(obj);
            if (!entity.Kind.StartsWith("prop_physics", StringComparison.Ordinal)) return;
            int group = (int)entity.Keys.Number("collisiongroup");
            if (entity.HasFlag(4) || group is 1 or 2)
                Set(obj, SourceMask.Physics | SourceMask.Shot, true);
            else if (group == 3)
                Set(obj, SourceMask.All & ~SourceMask.Player);
        }

        internal static void DisableShadows(GameObject obj)
        {
            foreach (var renderer in obj.GetComponentsInChildren<Renderer>(true))
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    internal sealed partial class SourceEntityIO
    {
        private readonly List<(Collider Shape, SourceCollision Rule)> restricted = new();

        internal void BindCollision()
        {
            restricted.Clear();
            foreach (var rule in GetComponentsInChildren<SourceCollision>(true))
                foreach (var collider in rule.GetComponents<Collider>()) restricted.Add((collider, rule));
            foreach (var actor in actors)
                if (actor.Object && actor.Object.TryGetComponent<Rigidbody>(out var body) && !IsMover(actor.Entity.Kind))
                    FilterContacts(body.gameObject, SourceMask.Physics, actor);
        }

        internal void FilterContacts(GameObject obj, SourceMask role, Actor other = null)
        {
            if (!obj || restricted.Count == 0) return;
            var shapes = obj.GetComponentsInChildren<Collider>(true);
            // junk lies on tables just fine. it's other junk it can't be bothered with.
            bool junk = obj.TryGetComponent<SourceCollision>(out var mine) && mine.DebrisGroup;
            foreach (var (shape, rule) in restricted)
            {
                if (!shape || rule.VehiclesOnly) continue;
                bool ignore = (rule.Mask & role) == 0 || junk && role == SourceMask.Physics && rule.DebrisGroup;
                if (!ignore && role == SourceMask.Physics && !string.IsNullOrEmpty(rule.FilterName))
                    ignore = !MatchesFilter(Find(rule.FilterName), obj, other, false);
                if (!ignore) continue;
                foreach (var own in shapes)
                    if (own != shape && !own.isTrigger) Physics.IgnoreCollision(own, shape);
            }
        }
    }
}
