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
using UnityEngine;
using UnityEngine.Pool;

namespace GPhys.Types
{
    internal sealed class WeaponSupportGrip
    {
        private Vector3 localAnchor;
        private Quaternion wristOffset, aim = Quaternion.identity, aimWorld = Quaternion.identity;
        private bool aimWorldValid;
        private float blend;

        internal bool IsHeld { get; private set; }
        internal Vector3 AnchorSlide { get; set; }
        internal bool IsBlending => blend > 0f || IsHeld;

        internal void Grab(Pose weaponHand, Pose right, Pose left, Vector3 palm)
        {
            localAnchor = Quaternion.Inverse(right.rotation) * (palm - right.position);
            wristOffset = Quaternion.Inverse(right.rotation) * left.rotation;
            aim = Quaternion.identity;
            aimWorldValid = false;
            AnchorSlide = Vector3.zero;
            IsHeld = true;
        }

        internal void Release() => IsHeld = false;

        internal void Reset()
        {
            Release();
            blend = 0f;
        }

        internal void Solve(Pose right, Pose left, float scale, float dt, out Pose rightPose, out Pose leftPose)
        {
            rightPose = right;
            leftPose = left;
            blend = Mathf.MoveTowards(blend, IsHeld ? 1f : 0f, dt / (IsHeld ? .06f : .1f));
            if (blend <= 0f)
            {
                aim = Quaternion.identity;
                return;
            }

            if (IsHeld)
            {
                var inverse = Quaternion.Inverse(right.rotation);
                Vector3 trackedLeft = inverse * (left.position - right.position);
                if (localAnchor.sqrMagnitude > .0004f && trackedLeft.sqrMagnitude > .0016f * scale * scale)
                {
                    var target = right.rotation * SwingTo(localAnchor, trackedLeft);
                    aimWorld = aimWorldValid ? Quaternion.Slerp(aimWorld, target, 1f - Mathf.Exp(-45f * dt)) : target;
                    aimWorldValid = true;
                    aim = inverse * aimWorld;
                }
            }
            float weight = Mathf.SmoothStep(0f, 1f, blend);
            rightPose = new Pose(right.position, right.rotation * Quaternion.Slerp(Quaternion.identity, aim, weight));
            leftPose = new Pose(Vector3.Lerp(left.position, rightPose.position + rightPose.rotation * (localAnchor + AnchorSlide), weight),
                Quaternion.Slerp(left.rotation, rightPose.rotation * wristOffset, weight));
        }

        internal static Quaternion SwingTo(Vector3 from, Vector3 to) => Quaternion.FromToRotation(from, to);
    }

    internal sealed class WeaponGripGeometry
    {
        private readonly Collider[] colliders;
        private readonly Renderer[] renderers;
        private static readonly Vector3[] MeshQueryAxes = { Vector3.right, Vector3.up, Vector3.forward };

        internal WeaponGripGeometry(Transform weapon)
        {
            colliders = weapon.GetComponentsInChildren<Collider>(true);
            renderers = weapon.GetComponentsInChildren<Renderer>(true);
        }

        internal bool TryGetPalm(Vector3 hand, float reach, float clearance, out Vector3 palm)
        {
            palm = default;
            bool found = false;
            float nearest = reach * reach;
            bool synced = false;

            foreach (var collider in colliders)
            {
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy) continue;
                var transform = collider.transform;
                if (collider is BoxCollider box)
                {
                    var point = ClosestBoxSurface(transform, new Bounds(box.center, box.size), hand, out var normal);
                    Consider(point, normal, hand, clearance, ref nearest, ref palm, ref found);
                }
                else if (collider is SphereCollider or CapsuleCollider || collider is MeshCollider { convex: true })
                {
                    var point = Physics.ClosestPoint(hand, collider, transform.position, transform.rotation);
                    if ((point - hand).sqrMagnitude <= nearest && point == hand && !synced)
                    {
                        Physics.SyncTransforms();
                        synced = true;
                    }
                    if (point == hand)
                        TestSurface(collider, hand, reach, clearance, ref nearest, ref palm, ref found);
                    else
                        Consider(point, (hand - point).normalized, hand, clearance, ref nearest, ref palm, ref found);
                }
                else if (collider is MeshCollider)
                {
                    if (!synced)
                    {
                        Physics.SyncTransforms();
                        synced = true;
                    }
                    TestSurface(collider, hand, reach, clearance, ref nearest, ref palm, ref found);
                }
            }

            if (colliders.Length != 0) return found;

            return TryGetRenderedSurface(hand, clearance, ref nearest, ref palm);
        }

        private bool TryGetRenderedSurface(Vector3 hand, float clearance, ref float nearest, ref Vector3 palm)
        {
            Mesh baked = null;
            bool found = false;
            try
            {
                foreach (var renderer in renderers)
                {
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                        renderer.bounds.SqrDistance(hand) > nearest) continue;
                    if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh != null)
                    {
                        if (baked == null) baked = new Mesh();
                        skin.BakeMesh(baked, useScale: false);
                        TestTriangles(baked, skin.transform.localToWorldMatrix, hand, clearance, ref nearest, ref palm, ref found);
                    }
                    else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) &&
                        filter.sharedMesh != null)
                    {
                        if (filter.sharedMesh.isReadable)
                        {
                            TestTriangles(filter.sharedMesh, renderer.localToWorldMatrix, hand, clearance,
                                ref nearest, ref palm, ref found);
                        }
                        else
                        {
                            var surface = ClosestBoxSurface(renderer.transform, renderer.localBounds, hand, out var normal);
                            Consider(surface, normal, hand, clearance, ref nearest, ref palm, ref found);
                        }
                    }
                }
                return found;
            }
            finally
            {
                if (baked != null)
                {
                    if (Application.isPlaying) Object.Destroy(baked);
                    else Object.DestroyImmediate(baked);
                }
            }
        }

        private static void TestTriangles(Mesh mesh, Matrix4x4 localToWorld, Vector3 hand, float clearance,
            ref float nearest, ref Vector3 palm, ref bool found)
        {
            using var vertexLease = ListPool<Vector3>.Get(out List<Vector3> vertices);
            using var indexLease = ListPool<int>.Get(out List<int> indices);
            mesh.GetVertices(vertices);
            for (int i = 0; i < vertices.Count; i++) vertices[i] = localToWorld.MultiplyPoint3x4(vertices[i]);

            float facing = localToWorld.determinant < 0f ? -1f : 1f;
            for (int part = 0; part < mesh.subMeshCount; part++)
            {
                if (mesh.GetTopology(part) != MeshTopology.Triangles) continue;
                mesh.GetTriangles(indices, part);
                for (int i = 0; i < indices.Count; i += 3)
                {
                    Vector3 a = vertices[indices[i]], b = vertices[indices[i + 1]], c = vertices[indices[i + 2]];
                    Vector3 normal = Vector3.Cross(b - a, c - a);
                    float areaSquared = normal.sqrMagnitude;
                    if (areaSquared < 1e-16f) continue;
                    float planeDistance = Vector3.Dot(hand - a, normal);
                    if (planeDistance * planeDistance > nearest * areaSquared) continue;

                    Vector3 surface = hand - normal * (planeDistance / areaSquared);
                    if (Vector3.Dot(Vector3.Cross(b - a, surface - a), normal) < 0f ||
                        Vector3.Dot(Vector3.Cross(c - b, surface - b), normal) < 0f ||
                        Vector3.Dot(Vector3.Cross(a - c, surface - c), normal) < 0f)
                    {
                        surface = ClosestEdgePoint(a, b, hand);
                        Vector3 edge = ClosestEdgePoint(b, c, hand);
                        if ((edge - hand).sqrMagnitude < (surface - hand).sqrMagnitude) surface = edge;
                        edge = ClosestEdgePoint(c, a, hand);
                        if ((edge - hand).sqrMagnitude < (surface - hand).sqrMagnitude) surface = edge;
                    }
                    Consider(surface, normal * (facing / Mathf.Sqrt(areaSquared)), hand, clearance, ref nearest, ref palm, ref found);
                }
            }
        }

        private static Vector3 ClosestEdgePoint(Vector3 start, Vector3 end, Vector3 point)
        {
            Vector3 edge = end - start;
            return start + edge * Mathf.Clamp01(Vector3.Dot(point - start, edge) / edge.sqrMagnitude);
        }

        private static void TestSurface(Collider collider, Vector3 hand, float reach, float clearance,
            ref float nearest, ref Vector3 palm, ref bool found)
        {
            if (collider.bounds.SqrDistance(hand) > nearest) return;
            foreach (var axis in MeshQueryAxes)
            {
                var offset = collider.transform.TransformDirection(axis) * reach;
                if (collider.Raycast(new Ray(hand + offset, -offset.normalized), out var first, 2f * reach))
                    Consider(first.point, first.normal, hand, clearance, ref nearest, ref palm, ref found);
                if (collider.Raycast(new Ray(hand - offset, offset.normalized), out var second, 2f * reach))
                    Consider(second.point, second.normal, hand, clearance, ref nearest, ref palm, ref found);
            }
        }

        private static Vector3 ClosestBoxSurface(Transform transform, Bounds bounds, Vector3 hand, out Vector3 normal)
        {
            var local = transform.InverseTransformPoint(hand);
            var point = bounds.ClosestPoint(local);
            if (bounds.Contains(local))
            {
                Vector3 offset = local - bounds.center;
                Vector3 distance = bounds.extents - new Vector3(Mathf.Abs(offset.x), Mathf.Abs(offset.y), Mathf.Abs(offset.z));
                Vector3 scale = transform.lossyScale;
                var clearance = Vector3.Scale(distance, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                int axis = clearance.x <= clearance.y && clearance.x <= clearance.z ? 0 : clearance.y <= clearance.z ? 1 : 2;
                float sign = local[axis] < bounds.center[axis] ? -1f : 1f;
                point[axis] = bounds.center[axis] + sign * bounds.extents[axis];
                var localNormal = Vector3.zero;
                localNormal[axis] = sign;
                normal = transform.worldToLocalMatrix.transpose.MultiplyVector(localNormal).normalized;
                return transform.TransformPoint(point);
            }
            var surface = transform.TransformPoint(point);
            normal = (hand - surface).normalized;
            return surface;
        }

        private static void Consider(Vector3 surface, Vector3 normal, Vector3 hand, float clearance,
            ref float nearest, ref Vector3 palm, ref bool found)
        {
            float distance = (hand - surface).sqrMagnitude;
            if (distance > nearest) return;
            nearest = distance;
            palm = surface + normal * clearance;
            found = true;
        }
    }
}
