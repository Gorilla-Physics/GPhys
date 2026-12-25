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

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class MapLadder
    {
        public BoxCollider attached, released;
        public Rigidbody body;
        private bool previousGravity, suppressJump;
        private Vector3 normal;
        private const float DismountRadius = 100f * GoldSrcBsp.UnitsToMetres;
        private const float DismountLift = 1f * GoldSrcBsp.UnitsToMetres;
        private const float DismountFacing = .5f;
        private static readonly Collider[] hullOverlaps = new Collider[32];

        internal readonly struct DismountLookup
        {
            internal readonly Func<BoxCollider, IReadOnlyList<Vector3>> Nodes;
            internal readonly Vector3 Eye;

            internal DismountLookup(Func<BoxCollider, IReadOnlyList<Vector3>> nodes, Vector3 eye)
            {
                Nodes = nodes;
                Eye = eye;
            }
        }

        internal bool Step(IReadOnlyList<BoxCollider> ladders, Collider player, Rigidbody rigidbody, Vector3 forward,
            Vector3 right, Vector2 input, bool jump, bool grounded, out Vector3 velocity, out bool consumedJump, bool freeFacing = false,
            DismountLookup dismounts = default)
        {
            velocity = Vector3.zero;
            if (!jump) suppressJump = false;
            consumedJump = suppressJump;
            if (released && !Touches(released, player)) released = null;
            if (body && (body != rigidbody || !Touches(attached, player)))
            {
                if (body == rigidbody && TryDismount(player, forward, dismounts.Eye, dismounts.Nodes?.Invoke(attached), out var destination))
                {
                    Place(player, rigidbody, destination);
                    rigidbody.linearVelocity = Vector3.zero;
                    Release();
                    return false;
                }
                Release();
            }
            if (!body)
            {
                if (jump && suppressJump) return false;
                foreach (var ladder in ladders)
                {
                    if (ladder == released || !Touches(ladder, player)) continue;
                    var size = Vector3.Scale(ladder.size, ladder.transform.lossyScale);
                    var axis = Mathf.Abs(size.x) < Mathf.Abs(size.z) ? Vector3.right : Vector3.forward;
                    var candidate = ladder.transform.TransformDirection(axis);
                    if (Vector3.Dot(player.bounds.center - ladder.bounds.center, candidate) < 0f) candidate = -candidate;
                    if (freeFacing)
                    {
                        var approach = Vector3.ProjectOnPlane(player.bounds.center - ladder.bounds.center, Vector3.up);
                        candidate = (approach.sqrMagnitude > .0001f ? approach : -forward).normalized;
                    }
                    if (input.y <= 0f || jump || Vector3.Dot(forward, candidate) > -.1f) continue;
                    attached = ladder;
                    normal = candidate;
                    body = rigidbody;
                    previousGravity = body.useGravity;
                    body.useGravity = false;
                    break;
                }
                if (!body) return false;
            }
            if (jump)
            {
                released = attached;
                suppressJump = consumedJump = true;
                Release();
                velocity = Vector3.ProjectOnPlane(normal, Vector3.up).normalized * .85f;
                rigidbody.linearVelocity = velocity;
                return true;
            }
            velocity = DesktopVelocity(forward, right, normal, input, grounded);
            body.linearVelocity = velocity;
            return true;
        }

        internal void Release()
        {
            if (body)
            {
                body.useGravity = previousGravity;
                var velocity = body.linearVelocity;
                velocity.y = 0f;
                body.linearVelocity = velocity;
            }
            body = null;
            attached = null;
        }

        // hl_gamemovement.cpp:423 ExitLadderViaDismountNode without strict or alternate:
        // nearest clear spot within 100 HU of the player origin, lifted 1 HU, facing dot above 0.5, keep the best dot.
        private static bool TryDismount(Collider player, Vector3 forward, Vector3 eye, IReadOnlyList<Vector3> dismounts,
            out Vector3 destination)
        {
            destination = default;
            if (dismounts == null || dismounts.Count == 0 || !player) return false;
            Bounds bounds = player.bounds;
            Vector3 origin = new(bounds.center.x, bounds.min.y, bounds.center.z);
            float radiusSqr = DismountRadius * DismountRadius;
            var nearby = new List<(float DistanceSqr, Vector3 Spot)>();
            for (int i = 0; i < dismounts.Count; i++)
            {
                float distanceSqr = (dismounts[i] - origin).sqrMagnitude;
                if (distanceSqr <= radiusSqr) nearby.Add((distanceSqr, dismounts[i]));
            }
            nearby.Sort((left, right) => left.DistanceSqr.CompareTo(right.DistanceSqr));
            bool found = false;
            float bestDot = -99999f;
            for (int i = 0; i < nearby.Count; i++)
            {
                Vector3 spot = nearby[i].Spot + Vector3.up * DismountLift;
                if (!HullClear(spot, player)) continue;
                Vector3 toSpot = spot - eye;
                toSpot.y = 0f;
                float distance = toSpot.magnitude;
                if (distance < .0001f) continue;
                float dot = Vector3.Dot(toSpot / distance, forward);
                if (dot < DismountFacing || dot <= bestDot) continue;
                destination = spot;
                bestDot = dot;
                found = true;
            }
            return found;
        }

        private static bool HullClear(Vector3 feet, Collider player)
        {
            Bounds bounds = player.bounds;
            Vector3 center = feet + Vector3.up * bounds.extents.y;
            int count = Physics.OverlapBoxNonAlloc(center, bounds.extents, hullOverlaps, Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = hullOverlaps[i];
                if (hit == player || player.attachedRigidbody && hit.attachedRigidbody == player.attachedRigidbody) continue;
                return false;
            }
            return true;
        }

        private static void Place(Collider player, Rigidbody rigidbody, Vector3 feet)
        {
            Bounds bounds = player.bounds;
            Vector3 target = feet + Vector3.up * (bounds.center.y - bounds.min.y);
            rigidbody.transform.position += target - bounds.center;
            Physics.SyncTransforms();
        }

        private static bool Touches(BoxCollider ladder, Collider player) =>
            ladder && ladder.enabled && ladder.gameObject.activeInHierarchy && ladder.bounds.Intersects(player.bounds) &&
            Physics.ComputePenetration(ladder, ladder.transform.position, ladder.transform.rotation, player,
                player.transform.position, player.transform.rotation, out _, out _);

        internal static Vector3 DesktopVelocity(Vector3 forward, Vector3 right, Vector3 normal, Vector2 input, bool grounded)
        {
            float speed = 200f * GoldSrcBsp.UnitsToMetres;
            Vector3 wish = (forward * input.y + right * input.x) * speed;
            float intoSurface = Vector3.Dot(wish, normal);
            Vector3 climb = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
            Vector3 velocity = wish - intoSurface * (normal + climb);
            return grounded && intoSurface > 0f ? Vector3.ProjectOnPlane(wish, Vector3.up) : velocity;
        }
    }
}
