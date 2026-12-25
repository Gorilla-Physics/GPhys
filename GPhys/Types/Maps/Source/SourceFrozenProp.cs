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
    // CPhysicsProp and CPhysBox before anybody touched them. stuck in place until something hits hard enough or a gravity gun asks nicely.
    internal sealed class SourceFrozenProp : MonoBehaviour
    {
        internal SourceEntityIO Map;
        internal SourceEntityIO.Actor Actor;
        internal float Force, Damage;
        internal bool Grabbable, IgnoresPlayer;

        private void OnCollisionEnter(Collision contact)
        {
            if (Force <= 0f || !contact.rigidbody || IgnoresPlayer && Map.IsLocalPlayer(contact.gameObject)) return;
            if (contact.relativeVelocity.magnitude / SourceBsp.Units * contact.rigidbody.mass >= Force) Free();
        }

        internal void Hurt(float health)
        {
            if (Damage > 0f && health < Damage) Free();
        }

        internal static void Grabbed(Collider part)
        {
            if (part && part.GetComponentInParent<SourceFrozenProp>() is { Grabbable: true } prop) prop.Free();
        }

        private void Free()
        {
            Force = Damage = 0f;
            if (Map && !Actor.Removed) Map.EnableMotion(Actor);
            Destroy(this);
        }
    }

    internal sealed partial class SourceEntityIO
    {
        private void ConfigureRest(Actor actor, Rigidbody body)
        {
            var entity = actor.Entity;
            bool box = entity.Kind.StartsWith("func_", StringComparison.Ordinal);
            float force = entity.Keys.Number("forcetoenablemotion"), damage = entity.Keys.Number("damagetoenablemotion");
            bool grabbable = entity.HasFlag(box ? 0x20000u : 0x40u);
            if (force > 0f || damage > 0f) body.isKinematic = true;
            if (!body.isKinematic)
            {
                // pictures hang on walls because nobody told them about gravity yet.
                if (entity.HasFlag(box ? 0x1000u : 1u)) body.Sleep();
                return;
            }
            if (force <= 0f && damage <= 0f && !grabbable) return;
            var frozen = actor.Object.AddComponent<SourceFrozenProp>();
            frozen.Map = this;
            frozen.Actor = actor;
            frozen.Force = force;
            frozen.Damage = damage;
            frozen.Grabbable = grabbable;
            frozen.IgnoresPlayer = entity.HasFlag(box ? 0x800000u : 0x400u);
        }

        // havok's ancestor sweeps everything and never kicks. unity steps right over a floor with a street sign, and throws planks out of barrels.
        private static void Steady(Rigidbody body)
        {
            if (body.collisionDetectionMode == CollisionDetectionMode.Discrete) body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.maxDepenetrationVelocity = 2f;
        }

        // terrain only has a top. anything whose middle starts below it would get pushed out the wrong way.
        private void Unearth()
        {
            Physics.SyncTransforms();
            foreach (var actor in actors)
            {
                if (actor.TemplateOnly || actor.Removed || !actor.Object || !actor.Entity.Kind.StartsWith("prop_physics", StringComparison.Ordinal) ||
                    !actor.Object.TryGetComponent<Rigidbody>(out var body) || body.isKinematic) continue;
                float top = float.NegativeInfinity;
                foreach (var shape in actor.Object.GetComponents<Collider>())
                    if (shape.enabled && !shape.isTrigger) top = Mathf.Max(top, shape.bounds.max.y);
                Vector3 middle = body.worldCenterOfMass;
                float reach = top - middle.y;
                if (!(reach > 0f)) continue;
                float buried = 0f;
                int count = Physics.RaycastNonAlloc(new Vector3(middle.x, top + .01f, middle.z), Vector3.down, buriedHits, reach + .01f, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (buriedHits[i].collider is MeshCollider { convex: false } ground && !ground.attachedRigidbody && ground.transform.IsChildOf(transform) && SourceCollision.Blocks(ground, SourceMask.Physics))
                        buried = Mathf.Max(buried, buriedHits[i].point.y - middle.y);
                if (buried > 0f) actor.Object.transform.position += Vector3.up * (buried + SourceBsp.Units);
            }
            Physics.SyncTransforms();
        }

        private readonly RaycastHit[] buriedHits = new RaycastHit[32];

        // joints and collision setup wake everything up. back to bed.
        private void RestAgain()
        {
            foreach (var actor in actors)
            {
                bool box = actor.Entity.Kind is "func_physbox" or "func_physbox_multiplayer";
                if (actor.TemplateOnly || actor.Removed || !actor.Object || !box && !actor.Entity.Kind.StartsWith("prop_physics", StringComparison.Ordinal) ||
                    !actor.Entity.HasFlag(box ? 0x1000u : 1u)) continue;
                if (actor.Object.TryGetComponent<Rigidbody>(out var body) && !body.isKinematic) body.Sleep();
            }
        }
    }
}
