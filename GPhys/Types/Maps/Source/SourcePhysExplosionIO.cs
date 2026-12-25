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
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        // server/physobj.cpp:854-862
        private const uint PhysExplosionNoDamage = 0x1, PhysExplosionPushPlayer = 0x2, PhysExplosionRadial = 0x4,
            PhysExplosionTestLos = 0x8;

        private readonly RaycastHit[] physHits = new RaycastHit[16];

        private bool PhysExplosionInput(Actor actor, string input, GameObject activator)
        {
            if (actor.Entity.Kind != "env_physexplosion" || input != "explode") return false;
            PhysExplode(actor, activator);
            return true;
        }

        // server/physobj.cpp:888-1055 CPhysExplosion::Explode
        private void PhysExplode(Actor source, GameObject activator)
        {
            var keys = source.Entity.Keys;
            uint flags = source.Entity.SpawnFlags;
            float unit = SourceBsp.Units;
            Vector3 origin = source.Object.transform.position;
            float damage = keys.Number("magnitude");
            float radius = keys.Number("radius");
            float reach = radius > 0 ? radius : damage * 2.5f; // GetRadius
            float inner = keys.Number("inner_radius");
            string filter = keys.Get("targetentityname");
            var found = new HashSet<Actor>();
            bool named = false;

            // physobj.cpp:900-919 and entitylist.cpp:583-622,700-732,873-892. a name wins, otherwise the text is a class.
            if (filter.Length > 0)
            {
                if (filter[0] == '!')
                    named = filter.Equals("!player", System.StringComparison.OrdinalIgnoreCase) ||
                        filter.Equals("!activator", System.StringComparison.OrdinalIgnoreCase) && activator && activator == currentPlayer;
                else
                    foreach (var actor in actors)
                        if (PhysTargetActive(actor) && Match(filter, actor.Entity.Keys.Get("targetname")) && found.Add(actor)) named = true;
                if (!named)
                    foreach (var actor in actors)
                    {
                        if (actor == source || !PhysTargetActive(actor) ||
                            !actor.Entity.Kind.Equals(filter, System.StringComparison.OrdinalIgnoreCase)) continue;
                        if (reach * reach == 0f || (actor.Object.transform.position - origin).sqrMagnitude < reach * reach * unit * unit)
                            found.Add(actor);
                    }
            }
            else
                foreach (var actor in actors)
                    if (actor != source && PhysTargetActive(actor) && PhysSphereOverlaps(actor, origin, reach * unit)) found.Add(actor);

            // physobj.cpp:934-936: only takedamage entities with a vphysics object are affected, plus the player push path.
            foreach (var actor in found)
            {
                if (actor.Npc != null || !actor.Object || !actor.Object.TryGetComponent<Rigidbody>(out var body) || body.isKinematic) continue;
                Vector3 spot = actor.Object.TryGetComponent<Collider>(out var hull) ? hull.bounds.center : actor.Object.transform.position;
                PhysBlast(actor, origin, spot, damage, radius, inner, flags, activator, body);
            }

            // physobj.cpp:999-1044: PUSH_PLAYER handles the player inside the loop and skips damage.
            if ((flags & PhysExplosionPushPlayer) == 0 || !currentPlayer || !currentPlayer.transform) return;
            Collider playerHull = currentPlayer.GetComponent<Collider>();
            Bounds playerBounds = playerHull ? playerHull.bounds : new Bounds(currentPlayer.transform.position, Vector3.zero);
            bool candidate;
            if (filter.Length == 0)
                candidate = (playerBounds.ClosestPoint(origin) - origin).sqrMagnitude <= reach * reach * unit * unit;
            else if (named)
                candidate = filter.Equals("!player", System.StringComparison.OrdinalIgnoreCase) ||
                    filter.Equals("!activator", System.StringComparison.OrdinalIgnoreCase) && activator && activator == currentPlayer;
            else
                candidate = filter.Equals("player", System.StringComparison.OrdinalIgnoreCase) &&
                    (reach * reach == 0f || (currentPlayer.transform.position - origin).sqrMagnitude < reach * reach * unit * unit);
            if (!candidate) return;
            Vector3 playerSpot = playerHull ? playerBounds.center : currentPlayer.transform.position;
            Vector3 squash = origin;
            if ((flags & PhysExplosionRadial) != 0) squash.y = playerSpot.y; // source z is up, GPhys y is up
            float playerDist = Vector3.Distance(squash, playerSpot) / unit;
            if (radius != 0f && playerDist > radius) return;
            if ((flags & PhysExplosionTestLos) != 0 && PhysExplosionShielded(origin, playerSpot, inner, null)) return;
            PhysPushPlayer(source, origin, playerSpot, damage, radius);
        }

        private static bool PhysTargetActive(Actor actor) => !actor.Removed && !actor.TemplateOnly && actor.Object;

        // entitylist.cpp:700-732: FindEntityInSphere tests the entity bounds against the sphere.
        private static bool PhysSphereOverlaps(Actor actor, Vector3 center, float radius)
        {
            Collider hull = actor.Object.GetComponent<Collider>() ?? actor.Object.GetComponentInChildren<Collider>();
            Bounds bounds = hull ? hull.bounds : new Bounds(actor.Object.transform.position, Vector3.zero);
            return (bounds.ClosestPoint(center) - center).sqrMagnitude <= radius * radius;
        }

        private void PhysBlast(Actor actor, Vector3 origin, Vector3 spot, float damage, float radius, float inner,
            uint flags, GameObject activator, Rigidbody body)
        {
            float unit = SourceBsp.Units;
            Vector3 vecOrigin = origin;
            if ((flags & PhysExplosionRadial) != 0) vecOrigin.y = spot.y; // source z is up, GPhys y is up
            float flDist = Vector3.Distance(vecOrigin, spot) / unit;
            if (radius != 0f && flDist > radius) return; // physobj.cpp:957
            if ((flags & PhysExplosionTestLos) != 0 && PhysExplosionShielded(origin, spot, inner, actor.Object.transform)) return;
            float adjusted = Mathf.Max(1f, damage - flDist * .4f); // physobj.cpp:978-984, falloff 1 / 2.5
            Vector3 direction = spot - vecOrigin;
            if (direction.sqrMagnitude > 1e-12f && body)
            {
                // shared/takedamageinfo.cpp:301-322: force = min(damage * 300, 30000) with a 0.85..1.15 spread.
                float impulse = Mathf.Min(adjusted * 300f, 30000f) * UnityEngine.Random.Range(.85f, 1.15f) * unit;
                body.AddForce(direction.normalized * impulse, ForceMode.Impulse);
            }
            if ((flags & PhysExplosionNoDamage) == 0) PhysExplosionDamage(actor, adjusted, activator);
        }

        // physobj.cpp:1046-1052: TakeDamage hits props and breakables, NODAMAGE only calls VPhysicsTakeDamage.
        private void PhysExplosionDamage(Actor actor, float damage, GameObject activator)
        {
            string kind = actor.Entity.Kind;
            if (!IsBreakableKind(kind)) return;
            var keys = actor.Entity.Keys;
            float health = keys.Number("health", 0f);
            if (health <= 0f) return; // props.cpp:871-881: unbreakable props keep the force and ignore damage
            bool prop = kind.StartsWith("prop_", System.StringComparison.Ordinal);
            if (!prop && actor.Entity.HasFlag(BreakTriggerOnly)) return;
            if (damage < keys.Number("minhealthdmg", 0f)) return;
            if (kind == "func_breakable_surf")
            {
                if (keys.Number("surfacetype", 0f) == 0f)
                    Input(actor, "Break", damage.ToString(CultureInfo.InvariantCulture), activator);
            }
            else if (damage * (prop ? 1f : BreakableExplosionScale) >= health)
                Input(actor, "Break", damage.ToString(CultureInfo.InvariantCulture), activator);
        }

        // physobj.cpp:959-976: MASK_SOLID_BRUSHONLY trace from the origin or the inner radius sphere to the body.
        private bool PhysExplosionShielded(Vector3 origin, Vector3 spot, float inner, Transform owner)
        {
            float unit = SourceBsp.Units;
            Vector3 start = origin;
            if (inner != 0f)
            {
                Vector3 offset = spot - origin;
                if (offset.sqrMagnitude > 1e-12f) start = origin + offset.normalized * (inner * unit);
            }
            Vector3 delta = spot - start;
            float length = delta.magnitude;
            if (length < 1e-5f) return false;
            int count = Physics.RaycastNonAlloc(start, delta / length, physHits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = physHits[i];
                // brush only: moving props, npcs and the player do not shield anything.
                if (hit.collider.attachedRigidbody || hit.collider.GetComponentInParent<GPhys.Abstracts.GNPC>() ||
                    currentPlayer && hit.collider.transform.IsChildOf(currentPlayer.transform)) continue;
                if (owner && hit.collider.transform.IsChildOf(owner)) continue;
                if (hit.distance < length) return true;
            }
            return false;
        }

        // physobj.cpp:1017-1044: base velocity push along the raw origin-to-body direction.
        private void PhysPushPlayer(Actor source, Vector3 origin, Vector3 spot, float damage, float radius)
        {
            float unit = SourceBsp.Units;
            Vector3 direction = spot - origin;
            float length = direction.magnitude;
            if (length > 1e-5f)
            {
                direction /= length;
                float dist = length / unit;
                // RemapValClamped(dist, radius, radius * .75, 0, 1)
                float falloff = radius <= 0f ? 1f : Mathf.Clamp01((radius - dist) / (radius * .25f));
                var rig = GorillaLocomotion.GTPlayer.Instance;
                var body = rig && rig.playerRigidBody ? rig.playerRigidBody :
                    currentPlayer ? currentPlayer.GetComponentInParent<Rigidbody>() : null;
                if (body && !body.isKinematic) body.linearVelocity += direction * (damage * falloff * 2f * unit);
            }
            Fire(source, "OnPushedPlayer", source.Object, "", source.Object);
        }
    }
}
