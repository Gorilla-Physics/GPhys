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

using UnityEngine;

namespace GPhys.Types
{
    public static class AirPatrol
    {
        public static readonly int DefaultMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

        public static bool GroundBelow(Vector3 point, int mask, out float groundY, Transform ignore = null)
        {
            groundY = 0f;
            if (!Cast(point + Vector3.up * 0.5f, Vector3.down, 0f, 1000f, mask, ignore, out RaycastHit hit))
                return false;
            groundY = hit.point.y;
            return true;
        }

        static readonly RaycastHit[] s_Hits = new RaycastHit[64];

        static bool Cast(Vector3 origin, Vector3 dir, float radius, float distance, int mask, Transform ignore, out RaycastHit nearest,
            System.Predicate<Collider> blocks = null)
        {
            nearest = default;
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(origin, radius, dir, s_Hits, distance, mask, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(origin, dir, s_Hits, distance, mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var h = s_Hits[i];
                if (ignore != null && h.transform.IsChildOf(ignore) || blocks != null && !blocks(h.collider)) continue;
                var body = h.collider.attachedRigidbody;
                if (body != null && !body.isKinematic) continue;
                if (h.distance <= 0f && h.point == Vector3.zero) continue;
                if (h.distance < best) { best = h.distance; nearest = h; }
            }
            return best < float.MaxValue;
        }

        public static Vector3 ClampToBand(Vector3 point, float minAGL, float maxAGL, int mask)
        {
            if (!GroundBelow(point, mask, out float groundY))
            {
                var ground = PathFinder.GetClosestNode(point, PathFinder.PathNode.NodeType.Ground);
                if (ground == null) return point;
                groundY = ground.Position.y;
            }

            float low = groundY + minAGL, high = groundY + maxAGL;
            if (Physics.Raycast(new Vector3(point.x, groundY + 0.5f, point.z), Vector3.up, out RaycastHit roof, maxAGL, mask, QueryTriggerInteraction.Ignore))
            {
                high = Mathf.Min(high, roof.point.y - minAGL * 0.5f);
                if (high < low) low = high = (groundY + roof.point.y) * 0.5f;
            }
            point.y = Mathf.Clamp(point.y, low, high);
            return point;
        }

        public static Vector3 PickPoint(Vector3 from, float minDistance, float maxDistance, float minAGL, float maxAGL,
            int mask, Transform self = null, float radius = 3f)
        {
            var candidates = new System.Collections.Generic.List<Vector3>();
            foreach (var node in PathFinder.GetNodesOfType(PathFinder.PathNode.NodeType.Air))
            {
                Vector2 d = new Vector2(node.Position.x - from.x, node.Position.z - from.z);
                float sq = d.sqrMagnitude;
                if (sq < minDistance * minDistance || sq > maxDistance * maxDistance) continue;
                candidates.Add(node.Position);
            }

            for (int tries = 0; tries < 24 && candidates.Count > 0; tries++)
            {
                int i = Random.Range(0, candidates.Count);
                Vector3 point = ClampToBand(candidates[i], minAGL, maxAGL, mask);
                candidates.RemoveAt(i);
                if (Reachable(from, point, radius, mask, self)) return point;
            }

            for (int tries = 0; tries < 12; tries++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(minDistance, maxDistance);
                Vector3 point = from + new Vector3(dir.x, 0f, dir.y);
                point.y = GroundBelow(point, mask, out float g) ? g + (minAGL + maxAGL) * 0.5f : from.y;
                point = ClampToBand(point, minAGL, maxAGL, mask);
                if (Reachable(from, point, radius, mask, self)) return point;
            }

            return ClampToBand(from, minAGL, maxAGL, mask);
        }

        public static bool Reachable(Vector3 from, Vector3 to, float radius, int mask, Transform self = null) =>
            Reachable(from, to, radius, mask, self, null);

        internal static bool Reachable(Vector3 from, Vector3 to, float radius, int mask, Transform self,
            System.Predicate<Collider> blocks)
        {
            Vector3 d = to - from;
            float dist = d.magnitude;
            return dist < 0.01f || !Cast(from, d / dist, radius, dist, mask, self, out _, blocks);
        }

        public static Vector3 AvoidTerrain(Transform self, Vector3 velocity, Vector3 target, float clearance, float radius, int mask)
        {
            Vector3 position = self.position;
            Vector3 flatVel = new Vector3(velocity.x, 0f, velocity.z);
            float required = float.NegativeInfinity;
            for (int i = 0; i <= 4; i++)
            {
                if (Cast(position + flatVel * (i * 0.5f), Vector3.down, 0f, 1000f, mask, self, out RaycastHit ground))
                    required = Mathf.Max(required, ground.point.y + clearance);
            }

            Vector3 toTarget = target - position;
            float dist = toTarget.magnitude;
            if (dist > 0.01f && Cast(position, toTarget / dist, radius,
                Mathf.Min(dist, Mathf.Max(velocity.magnitude * 3f, radius * 4f)), mask, self, out RaycastHit hit)
                && hit.normal.y > -0.3f)
            {
                required = Mathf.Max(required, Mathf.Min(hit.point.y, position.y) + clearance);
            }

            if (target.y < required) target.y = required;
            return target;
        }

        public class Progress
        {
            private Vector3 point;
            private float best = float.MaxValue, since, started;

            public bool Stalled(Vector3 target, Vector3 position, float patience, float maxTime = 30f)
            {
                float d = Vector3.Distance(target, position);
                if (target != point)
                {
                    point = target;
                    best = d;
                    since = started = Time.time;
                    return false;
                }
                if (d < best - 1f)
                {
                    best = d;
                    since = Time.time;
                }
                return Time.time - since > patience || Time.time - started > maxTime;
            }
        }
    }
}
