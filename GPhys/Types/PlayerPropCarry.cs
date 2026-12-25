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
using GPhys.PhysNetwork;
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Objects;
using UnityEngine;
using UnityEngine.Pool;

namespace GPhys.Types
{
    internal sealed class PlayerPropCarry
    {
        private static readonly HashSet<Rigidbody> Held = new();
        internal static bool IsLocallyHeld(Rigidbody body) => body && Held.Contains(body);

        internal static Func<Rigidbody, bool> RemoteOwned, CanTake, Take;

        private static bool IsRemote(Rigidbody body, NetworkedObject networked) =>
            networked != null && !networked.isMine || RemoteOwned != null && RemoteOwned(body);
        private readonly List<(Collider Carrier, Collider Prop)> ignored = new();
        private readonly List<Collider> heldColliders = new();
        private Behaviour target;
        private NetworkedObject networked;
        private Rigidbody body;
        private float carriedMass;
        private Vector3 localPoint;
        private Vector3 carrierOffset;
        private Quaternion rotationOffset;
        private Vector3 lastPlayerPosition, travelOffset, lastTargetPosition;
        private Vector3 expectedPosition, expectedVelocity, lastBodyPosition;
        private bool hasPrediction;
        internal bool IsHolding => !ReferenceEquals(body, null);
        internal Rigidbody HeldBody => body;
        internal float SupportedForce { get; private set; }
        internal Vector3 ExternalMotion { get; private set; }

        private Vector3 GrabPoint => body.position + body.rotation * localPoint;

        internal static bool IsActiveCollider(Collider collider) =>
            collider != null && collider.enabled && collider.gameObject.activeInHierarchy;

        internal static bool TryGetTarget(Collider collider, out Behaviour target, out Rigidbody body)
        {
            target = null;
            body = collider != null ? collider.attachedRigidbody : null;
            bool remote = body != null && RemoteOwned != null && RemoteOwned(body);
            if (body == null || collider.isTrigger || body.isKinematic && !remote || Held.Contains(body) ||
                VehicleHandCollisions.Contains(collider)) return false;
            target = collider.GetComponentInParent<Ragdoll>();
            if (target == null || target is Ragdoll)
            {
                var prop = collider.GetComponentInParent<PhysicObject>();
                if (prop != null && (prop.GibDebris || prop.rb == null || prop.rb == body))
                    target = prop;
                else if (collider.TryGetComponent<GoldSrcActor>(out var brush) && brush.IsPushable) target = brush;
                else return false;
            }
            if (target == null || !target.isActiveAndEnabled) return false;
            var networked = target.GetComponentInParent<NetworkedObject>();
            return !IsRemote(body, networked) || CanTake != null && CanTake(body);
        }

        internal bool TryGrab(Collider collider, Vector3 point, Pose carrier, Vector3 playerPosition,
            IReadOnlyList<Collider> carrierColliders,
            bool keepCarrierOffset, Vector3? gripTarget = null)
        {
            if (IsHolding || !TryGetTarget(collider, out var candidate, out var candidateBody)) return false;
            var candidateNetwork = candidate.GetComponentInParent<NetworkedObject>();
            if (IsRemote(candidateBody, candidateNetwork) && (Take == null || !Take(candidateBody) ||
                IsRemote(candidateBody, candidateNetwork) || candidateBody.isKinematic)) return false;
            target = candidate;
            networked = candidateNetwork;
            body = candidateBody;
            Held.Add(body);
            carriedMass = body.mass;
            if (target is Ragdoll)
            {
                carriedMass = 0f;
                using (ListPool<Rigidbody>.Get(out var bones))
                {
                    target.GetComponentsInChildren(bones);
                    foreach (var bone in bones)
                        if (!bone.isKinematic) carriedMass += bone.mass;
                }
            }
            localPoint = Quaternion.Inverse(body.rotation) * (point - body.position);
            var inverse = Quaternion.Inverse(carrier.rotation);
            carrierOffset = keepCarrierOffset ? inverse * ((gripTarget ?? point) - carrier.position) : Vector3.zero;
            rotationOffset = inverse * body.rotation;
            lastPlayerPosition = playerPosition;
            lastTargetPosition = carrier.position + carrier.rotation * carrierOffset;

            body.GetComponentsInChildren(heldColliders);
            foreach (var carrierCollider in carrierColliders)
                IgnoreCarrierCollider(carrierCollider);
            return true;
        }

        internal void IgnoreCarrierCollider(Collider carrierCollider)
        {
            if (body == null || !IsActiveCollider(carrierCollider)) return;
            foreach (var propCollider in heldColliders)
            {
                if (!IsActiveCollider(propCollider) || propCollider.attachedRigidbody != body || propCollider.isTrigger ||
                    carrierCollider == propCollider || Physics.GetIgnoreCollision(carrierCollider, propCollider)) continue;
                Physics.IgnoreCollision(carrierCollider, propCollider, true);
                ignored.Add((carrierCollider, propCollider));
            }
        }

        internal void Follow(Pose carrier, Vector3 playerPosition, bool canTravel, float releaseDistance)
        {
            SupportedForce = 0f;
            ExternalMotion = Vector3.zero;
            if (ReferenceEquals(body, null)) return;
            if (body == null || target == null || !target.isActiveAndEnabled || body.isKinematic ||
                IsRemote(body, networked))
            {
                Release();
                return;
            }

            Vector3 point = GrabPoint;
            Vector3 gripPosition = carrier.position + carrier.rotation * carrierOffset;
            if ((gripPosition - point).sqrMagnitude > releaseDistance * releaseDistance)
            {
                Release();
                return;
            }

            float dt = Time.fixedDeltaTime;
            travelOffset = canTravel ? Vector3.MoveTowards(travelOffset, Vector3.zero, 3f * dt)
                : travelOffset + playerPosition - lastPlayerPosition;
            lastPlayerPosition = playerPosition;
            Vector3 targetPosition = gripPosition - travelOffset;
            Vector3 targetVelocity = Vector3.ClampMagnitude((targetPosition - lastTargetPosition) / dt, 5f);
            lastTargetPosition = targetPosition;
            Vector3 desiredVelocity = Vector3.ClampMagnitude(targetVelocity + (targetPosition - point) * 12f, 6f);
            float gain = Mathf.Min(24f * Mathf.Sqrt(carriedMass), .8f * body.mass / dt);
            var force = Vector3.ClampMagnitude((desiredVelocity - body.linearVelocity) * gain, 480f);
            body.AddForce(force);

            var gravity = Physics.gravity;
            if (body.useGravity)
                SupportedForce = Mathf.Clamp(Vector3.Dot(force, -gravity.normalized), 0f, carriedMass * gravity.magnitude);

            if (target is PhysicObject or GoldSrcActor)
            {
                var difference = carrier.rotation * rotationOffset * Quaternion.Inverse(body.rotation);
                difference.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                var desiredSpin = axis * (angle * Mathf.Deg2Rad * 12f);
                float spinStrength = Mathf.Clamp(Mathf.Sqrt(3f / carriedMass), .15f, 1f);
                body.AddTorque(Vector3.ClampMagnitude((desiredSpin - body.angularVelocity) * 18f, 60f) * spinStrength,
                    ForceMode.Acceleration);

                if (canTravel && hasPrediction)
                {
                    Vector3 moved = body.position - lastBodyPosition;
                    if (moved.sqrMagnitude < .25f)
                    {
                        Vector3 movedDirection = moved.normalized;
                        float extraSpeed = Vector3.Dot(body.position - expectedPosition, movedDirection) / dt;
                        ExternalMotion = movedDirection * Mathf.Clamp(extraSpeed - .1f, 0f, moved.magnitude / dt);

                        Vector3 speed = body.linearVelocity;
                        Vector3 speedDirection = speed.normalized;
                        float speedChange = Vector3.Dot(body.linearVelocity - expectedVelocity, speedDirection);
                        if (speedChange > .1f)
                        {
                            Vector3 extra = speedDirection * Mathf.Min(speedChange - .1f, speed.magnitude);
                            if (extra.sqrMagnitude > ExternalMotion.sqrMagnitude) ExternalMotion = extra;
                        }
                    }
                }
                hasPrediction = canTravel;
                lastBodyPosition = body.position;
                expectedVelocity = body.linearVelocity + (force / body.mass + (body.useGravity ? gravity : Vector3.zero)) * dt;
                expectedVelocity = Vector3.ClampMagnitude(expectedVelocity * Mathf.Max(0f, 1f - body.linearDamping * dt),
                    body.maxLinearVelocity);
                expectedPosition = body.position + expectedVelocity * dt;
            }
        }

        internal Vector3 GetHandLag(Pose hand, float maxDistance)
        {
            if (body == null) return Vector3.zero;
            Vector3 lag = GrabPoint - (hand.position + hand.rotation * carrierOffset);
            return Vector3.ClampMagnitude(lag * (carriedMass / (carriedMass + 4f)), maxDistance);
        }

        internal void Release()
        {
            if (!ReferenceEquals(body, null)) Held.Remove(body);
            foreach (var (carrier, collider) in ignored)
                if (IsActiveCollider(carrier) && IsActiveCollider(collider))
                    Physics.IgnoreCollision(carrier, collider, false);
            ignored.Clear();
            heldColliders.Clear();
            body = null;
            target = null;
            networked = null;
            travelOffset = Vector3.zero;
            SupportedForce = 0f;
            ExternalMotion = Vector3.zero;
            hasPrediction = false;
        }
    }

    internal static class PlayerCarryLoad
    {
        internal static void Apply(Rigidbody player, float supportedForce, Vector3 externalMotion)
        {
            if (player == null || player.isKinematic) return;
            var gravity = Physics.gravity;
            if (supportedForce > 0f)
            {
                float addedAcceleration = Mathf.Min(supportedForce * .25f / player.mass, gravity.magnitude * .15f);
                player.AddForce(gravity.normalized * addedAcceleration, ForceMode.Acceleration);
            }
            if (externalMotion.sqrMagnitude > 0f)
            {
                Vector3 direction = externalMotion.normalized;
                float room = Mathf.Max(0f, 1.5f - Vector3.Dot(player.linearVelocity, direction));
                float speedChange = Mathf.Min(room, Mathf.Min(.18f, externalMotion.magnitude * .35f));
                player.AddForce(direction * speedChange, ForceMode.VelocityChange);
            }
        }
    }

    internal sealed class DesktopPropPickup
    {
        private readonly PlayerPropCarry carry = new();
        private RaycastHit[] useHits = new RaycastHit[16];
        private float distance;
        internal bool IsHolding => carry.IsHolding;
        internal float SupportedForce => carry.SupportedForce;
        internal Vector3 ExternalMotion => carry.ExternalMotion;

        internal bool TryGetUseHit(Transform view, Transform player, out RaycastHit hit)
        {
            hit = default;
            if (view == null) return false;
            var ray = new Ray(view.position, view.forward);
            int count = Physics.RaycastNonAlloc(ray, useHits, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            while (count == useHits.Length)
            {
                useHits = new RaycastHit[useHits.Length * 2];
                count = Physics.RaycastNonAlloc(ray, useHits, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            }

            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var candidate = useHits[i];
                if (candidate.distance >= closest) continue;
                var collider = candidate.collider;
                if (collider == null || (player != null && collider.transform.IsChildOf(player)) ||
                    (collider.isTrigger && collider.GetComponentInParent<Door>() == null)) continue;
                closest = candidate.distance;
                hit = candidate;
            }
            return hit.collider != null;
        }

        internal bool TryGrab(RaycastHit hit, Transform view, Vector3 playerPosition, IReadOnlyList<Collider> playerColliders)
        {
            float holdDistance = Mathf.Clamp(hit.distance, .9f, 1.6f);
            var target = new Pose(view.position + view.forward * holdDistance, view.rotation);
            if (!carry.TryGrab(hit.collider, hit.point, target, playerPosition, playerColliders, keepCarrierOffset: false)) return false;
            distance = holdDistance;
            return true;
        }

        internal void Follow(Transform view, Vector3 playerPosition, bool canTravel)
        {
            if (view == null) Release();
            else carry.Follow(new Pose(view.position + view.forward * distance, view.rotation), playerPosition, canTravel, 2f);
        }

        internal void Release() => carry.Release();
    }
}
