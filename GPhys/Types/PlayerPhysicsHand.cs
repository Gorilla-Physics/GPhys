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
using GPhys.Types.Gore;
using UnityEngine;

namespace GPhys.Types
{
    internal sealed class PlayerPhysicsHand
    {
        internal const int Layer = 2;
        internal const int LayerBit = 1 << Layer;
        internal const float RadiusScale = 1.2f;
        private static int activeHands;
        private static readonly Dictionary<Transform, PlayerPhysicsHand> Followers = new();
        private static readonly HashSet<Collider> ActiveColliders = new();
        internal static bool AnyActive => activeHands > 0;
        internal static bool IsPlayerHand(Collider collider) => collider && ActiveColliders.Contains(collider);

        private readonly Rigidbody body;
        private readonly SphereCollider sphere;
        private readonly Transform follower;
        private readonly Collider[] handColliders;
        private readonly IReadOnlyList<Collider> playerColliders;
        private readonly PlayerPropCarry carry = new();
        private PlayerPhysicsHand otherHand;
        private readonly int propLayers;
        private Collider[] nearby = new Collider[16];
        private RaycastHit[] obstructions = new RaycastHit[8];
        private bool active, wasGripping;
        private GibBody pulledRig;
        private Transform pullPoint;
        private Pose gripPose;
        private Rigidbody tearGrip, oppositeTearGrip;
        private GibPiecePart tearPart, oppositeTearPart;
        private float tearSpan;
        private Vector3 playerPositionAtGrip;
        internal bool IsHolding => carry.IsHolding || pulledRig && pulledRig.IsPrePullAt(pullPoint);
        internal void ForceReleaseCarried()
        {
            carry.Release();
            CancelArmPull();
        }
        internal float SupportedForce => carry.SupportedForce;
        internal Vector3 ExternalMotion => carry.ExternalMotion;

        internal PlayerPhysicsHand(Transform owner, string name, int propLayers, IReadOnlyList<Collider> playerColliders,
            Transform follower = null)
        {
            this.propLayers = propLayers;
            this.playerColliders = playerColliders;
            this.follower = follower;
            if (follower != null) Followers[follower] = this;
            var hand = new GameObject(name) { layer = Layer };
            hand.SetActive(false);
            hand.transform.SetParent(owner, false);
            body = hand.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            sphere = hand.AddComponent<SphereCollider>();
            sphere.includeLayers = propLayers;
            sphere.excludeLayers = ~propLayers;
            sphere.layerOverridePriority = 10;
            handColliders = new Collider[playerColliders.Count + 2];
            for (int i = 0; i < playerColliders.Count; i++) handColliders[i] = playerColliders[i];
            handColliders[playerColliders.Count] = sphere;
        }

        internal void PairWith(PlayerPhysicsHand other)
        {
            otherHand = other;
            handColliders[handColliders.Length - 1] = other.sphere;
        }

        internal void Step(Pose pose, float locomotionRadius, Vector3 playerPosition,
            bool canTravel, bool gripping, bool occupied, GibBody ownGibs = null, bool leftHand = false)
        {
            float radius = locomotionRadius * RadiusScale;
            if (!active)
            {
                body.transform.SetPositionAndRotation(pose.position, pose.rotation);
                sphere.radius = radius;
                body.gameObject.SetActive(true);
                foreach (var collider in playerColliders)
                    if (PlayerPropCarry.IsActiveCollider(collider)) Physics.IgnoreCollision(sphere, collider);
                VehicleHandCollisions.AddHand(sphere);
                ActiveColliders.Add(sphere);
                otherHand?.carry.IgnoreCarrierCollider(sphere);
                active = true;
                activeHands++;
            }

            if (!Mathf.Approximately(sphere.radius, radius)) sphere.radius = radius;
            float teleportDistance = Mathf.Max(.45f, radius * 10f);
            if ((pose.position - body.position).sqrMagnitude > teleportDistance * teleportDistance)
            {
                carry.Release();
                CancelArmPull();
                body.position = pose.position;
                body.rotation = pose.rotation;
            }
            else
            {
                body.MovePosition(pose.position);
                body.MoveRotation(pose.rotation);
            }

            playerPositionAtGrip = playerPosition;
            gripPose = pose;
            if (!gripping || occupied)
            {
                carry.Release();
                CancelArmPull();
            }
            else
            {
                if (pulledRig != ownGibs) CancelArmPull();
                if (pulledRig && pulledRig.IsPrePullAt(pullPoint))
                    pullPoint.SetPositionAndRotation(pose.position, pose.rotation);
                else if (!wasGripping)
                    BeginGrip(pose, radius, ownGibs, leftHand);
            }

            wasGripping = gripping;
            UpdatePieceTear();
            carry.Follow(pose, playerPosition, canTravel, Mathf.Max(.65f, radius * 12f));
        }

        private void UpdatePieceTear()
        {
            var held = carry.HeldBody;
            var other = otherHand?.carry.HeldBody;
            if (!held || !other)
            {
                tearGrip = oppositeTearGrip = null;
                tearPart = oppositeTearPart = null;
                return;
            }
            float span = Vector3.Distance(gripPose.position, otherHand.gripPose.position);
            if (tearGrip != held || oppositeTearGrip != other)
            {
                tearGrip = held;
                oppositeTearGrip = other;
                held.TryGetComponent(out tearPart);
                other.TryGetComponent(out oppositeTearPart);
                tearSpan = span;
                return;
            }
            if (!tearPart || !oppositeTearPart || !tearPart.Piece || tearPart.Piece != oppositeTearPart.Piece ||
                span < tearSpan + .35f) return;
            var first = tearPart.Part;
            var second = oppositeTearPart.Part;
            var origin = (held.position + other.position) * .5f;
            if (!tearPart.Piece.TearBetween(first, second, origin, out var firstPiece, out var secondPiece)) return;
            carry.Release();
            otherHand.carry.Release();
            GrabPiecePart(firstPiece, first);
            otherHand.GrabPiecePart(secondPiece, second);
        }

        private void GrabPiecePart(GibPiece piece, GibPart part)
        {
            var bone = piece.Part(part);
            if (!bone || !bone.TryGetComponent<Collider>(out var collider)) return;
            carry.TryGrab(collider, collider.ClosestPoint(gripPose.position), gripPose, playerPositionAtGrip,
                handColliders, keepCarrierOffset: true);
        }

        private void BeginGrip(Pose hand, float radius, GibBody ownGibs, bool leftHand)
        {
            bool hasProp = TryFindProp(hand.position, radius, out var target, out var point);
            if (ownGibs && ownGibs.TryGetArmGrab(!leftHand, hand.position, radius, out int bone, out var contact) &&
                (!hasProp || (contact - hand.position).sqrMagnitude < (point - hand.position).sqrMagnitude) &&
                ((contact - hand.position).sqrMagnitude <= .000001f || !IsObstructed(hand.position, contact, null)))
            {
                if (!pullPoint)
                {
                    pullPoint = new GameObject("Arm pull point").transform;
                    pullPoint.SetParent(body.transform.parent, false);
                }
                pullPoint.SetPositionAndRotation(hand.position, hand.rotation);
                if (ownGibs.PrePullArm(pullPoint, bone, contact, GrabTornArm))
                {
                    pulledRig = ownGibs;
                    return;
                }
            }

            if (hasProp) carry.TryGrab(target, point, hand, playerPositionAtGrip, handColliders, keepCarrierOffset: true);
        }

        private void GrabTornArm(GibTear tear)
        {
            pulledRig = null;
            if (!active || !wasGripping || !pullPoint) return;
            var part = tear.Piece.Part(tear.Piece.Data.BoneParts[tear.Bone]);
            if (!part || !part.TryGetComponent<Collider>(out var collider)) return;
            var hand = new Pose(pullPoint.position, pullPoint.rotation);
            carry.TryGrab(collider, tear.Point, hand, playerPositionAtGrip, handColliders, keepCarrierOffset: true,
                gripTarget: tear.HandTarget);
        }

        private void CancelArmPull()
        {
            if (pulledRig && pulledRig.IsPrePullAt(pullPoint)) pulledRig.GiveUp();
            pulledRig = null;
        }

        internal static void UpdateFollower(Transform follower)
        {
            if (follower == null || !Followers.TryGetValue(follower, out var hand) || !hand.IsHolding) return;
            var pose = new Pose(follower.position, follower.rotation);
            follower.position += hand.carry.GetHandLag(pose, hand.sphere.radius * 5f);
        }

        private bool TryFindProp(Vector3 position, float radius, out Collider closest, out Vector3 point)
        {
            int count = Physics.OverlapSphereNonAlloc(position, radius, nearby, propLayers, QueryTriggerInteraction.Ignore);
            while (count == nearby.Length)
            {
                nearby = new Collider[nearby.Length * 2];
                count = Physics.OverlapSphereNonAlloc(position, radius, nearby, propLayers, QueryTriggerInteraction.Ignore);
            }

            closest = null;
            point = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var collider = nearby[i];
                nearby[i] = null;
                if (!PlayerPropCarry.TryGetTarget(collider, out _, out var propBody)) continue;
                var contact = collider.ClosestPoint(position);
                float distance = (contact - position).sqrMagnitude;
                if (distance >= best) continue;
                if (distance > .000001f && IsObstructed(position, contact, propBody)) continue;
                closest = collider;
                point = contact;
                best = distance;
            }
            return closest != null;
        }

        private bool IsObstructed(Vector3 from, Vector3 to, Rigidbody target)
        {
            if (!Physics.Linecast(from, to, out var first, propLayers, QueryTriggerInteraction.Ignore) ||
                target && first.rigidbody == target) return false;
            if (!VehicleHandCollisions.Contains(first.collider)) return true;

            Vector3 direction = to - from;
            int count;
            while ((count = Physics.RaycastNonAlloc(from, direction.normalized, obstructions,
                direction.magnitude, propLayers, QueryTriggerInteraction.Ignore)) == obstructions.Length)
                System.Array.Resize(ref obstructions, obstructions.Length * 2);
            for (int i = 0; i < count; ++i)
            {
                var hit = obstructions[i];
                if ((!target || hit.rigidbody != target) && !VehicleHandCollisions.Contains(hit.collider)) return true;
            }
            return false;
        }

        internal void Dispose()
        {
            CancelArmPull();
            if (pullPoint) Object.Destroy(pullPoint.gameObject);
            carry.Release();
            if (!ReferenceEquals(follower, null) && Followers.TryGetValue(follower, out var hand) && hand == this)
                Followers.Remove(follower);
            if (active)
            {
                VehicleHandCollisions.RemoveHand(sphere);
                ActiveColliders.Remove(sphere);
                activeHands--;
                active = false;
            }
            if (body != null)
            {
                body.gameObject.SetActive(false);
                Object.Destroy(body.gameObject);
            }
        }
    }
}
