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

namespace GPhys.Types.Objects
{
    internal sealed class NpcPath
    {
        internal enum Movement { Ground, Strider, Fly, Track }

        internal readonly Movement Mode;
        internal readonly float Tolerance;
        internal PathCorner Corner { get; private set; }
        internal PathTrack Track { get; private set; }
        internal PathTrack Destination { get; private set; }
        internal Transform Node => Corner ? Corner.transform : Track ? Track.transform : null;
        internal bool Active => Node;
        internal float Speed { get; private set; }
        internal bool Run, Patrol, Breakable, Leading, Farthest = true;
        internal float LeadDistance;
        internal bool Waiting { get; private set; }
        internal bool Suspended;
        internal bool Steering => (Active || Mode == Movement.Track) && !Suspended;
        // striders only. where to put their feet on the way to the next corner, null for "just go".
        internal System.Func<Vector3, bool, List<Vector3>> Router;
        private readonly Queue<Vector3> legs = new();
        private Vector3 roamGoal;
        internal bool Moving => legs.Count > 0 && !Suspended || Active && Steering && !Waiting;
        internal Vector3 Goal => !Active ? holdPosition : Waiting && !Track ? owner.transform.position :
            Leading && !Patrol && leadPoint.HasValue && Track == Destination ? leadPoint.Value : Node.position;
        private Vector3? leadPoint, lastSelection;

        private readonly GameObject owner;
        private readonly HashSet<PathTrack> visited = new();
        private bool forward = true, forced;
        private float resume, nextSelection;
        private PathTrack passed;
        private Vector3 segmentStart, holdPosition;
        private int revision;

        internal NpcPath(GameObject owner, Movement mode, float tolerance, float speed)
        {
            this.owner = owner;
            holdPosition = owner.transform.position;
            Mode = mode;
            Tolerance = tolerance;
            Speed = speed;
        }

        internal void Clear()
        {
            revision++;
            holdPosition = owner.transform.position;
            Corner = null;
            Destination = Track = passed = null;
            Waiting = forced = Suspended = false;
            leadPoint = lastSelection = null;
            legs.Clear();
            nextSelection = 0;
            Speed = 0;
        }

        internal void Follow(PathCorner first, bool run)
        {
            Clear();
            Run = run;
            if (Mode == Movement.Strider)
            {
                var seen = new HashSet<PathCorner>();
                float best = float.PositiveInfinity;
                for (var point = first; point && seen.Add(point); point = point.GetNextPathCorner())
                {
                    float distance = (point.transform.position - owner.transform.position).sqrMagnitude;
                    if (distance < best) { best = distance; first = point; }
                }
            }
            SetCorner(first);
        }

        private void SetCorner(PathCorner point)
        {
            Corner = point;
            legs.Clear();
            if (!point) return;
            Plan(point.transform.position, false);
            if (point.Speed > 0) Speed = point.Speed;
            if (point.Activity is "ACT_RUN" or "RUN") Run = true;
            if (point.Activity is "ACT_WALK" or "WALK") Run = false;
        }

        private static bool Valid(PathTrack node) => node && node.IsPathEnabled();

        private PathTrack Best(PathTrack first, Vector3 position, bool farthest)
        {
            PathTrack best = null;
            float score = float.PositiveInfinity;
            visited.Clear();
            for (int side = 0; side < 2; side++)
            {
                var node = side == 0 ? first : first.GetPrevious();
                for (; Valid(node) && visited.Add(node); node = node.GetNextInDir(side == 0))
                {
                    float distance = (node.transform.position - position).sqrMagnitude;
                    if (farthest) distance = -distance;
                    if (distance < score) { best = node; score = distance; }
                }
            }
            return best;
        }

        private float Distance(PathTrack goal, bool ahead)
        {
            float distance = 0;
            visited.Clear();
            for (var p = Track; Valid(p) && visited.Add(p);)
            {
                if (p == goal) return distance;
                var next = p.GetNextInDir(ahead);
                if (!Valid(next)) break;
                distance += Vector3.Distance(p.transform.position, next.transform.position);
                p = next;
            }
            return float.PositiveInfinity;
        }

        internal void SetTrack(PathTrack point, bool specific)
        {
            if (!Valid(point)) return;
            if (Mode != Movement.Track)
            {
                Clear();
                Track = point;
                Plan(point.transform.position, false);
                return;
            }
            var nearest = Best(point, owner.transform.position, false);
            if (!nearest) return;
            if (!Track || !visited.Contains(Track))
            {
                float initialSpeed = Track ? 0 : Speed;
                Clear();
                Speed = initialSpeed;
                Track = nearest;
                segmentStart = owner.transform.position;
            }
            else if (!specific) return;

            revision++;
            Destination = specific ? point : nearest;
            forced = specific || Leading;
            leadPoint = lastSelection = null;
            nextSelection = 0;
            forward = Distance(Destination, true) <= Distance(Destination, false);
            Waiting = false;
        }

        private PathTrack Lead(PathTrack nearest, Vector3 target)
        {
            // best left the connected nodes in visited. project onto the segments before adding the lead.
            Vector3 point = nearest.transform.position;
            float best = (target - point).sqrMagnitude;
            PathTrack toward = nearest;
            foreach (var a in visited)
            {
                var b = a.GetNext();
                if (!Valid(b)) continue;
                Vector3 start = a.transform.position;
                Vector3 offset = b.transform.position - start;
                if (offset.sqrMagnitude < .000001f) continue;
                Vector3 hit = start + offset * Mathf.Clamp01(Vector3.Dot(target - start, offset) / offset.sqrMagnitude);
                float distance = (target - hit).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                point = hit;
                toward = LeadDistance >= 0 ? b : a;
            }

            float remaining = Mathf.Abs(LeadDistance);
            float travelled = 0;
            visited.Clear();
            while (true)
            {
                Vector3 end = toward.transform.position;
                float length = Vector3.Distance(point, end);
                if (remaining <= length)
                {
                    leadPoint = Vector3.MoveTowards(point, end, remaining);
                    return toward;
                }
                remaining -= length;
                point = end;
                if (!visited.Add(toward))
                {
                    if (travelled < .0001f) break;
                    remaining %= travelled;
                    visited.Clear();
                }
                var next = toward.GetNextInDir(LeadDistance >= 0);
                if (!Valid(next)) break;
                travelled += Vector3.Distance(point, next.transform.position);
                toward = next;
            }
            leadPoint = point;
            return toward;
        }

        private void SelectDestination(Transform enemy, float now)
        {
            if (!enemy || (Patrol || forced) && !Breakable) return;
            Patrol = false;
            if (!Leading && (now < nextSelection || lastSelection.HasValue &&
                (enemy.position - lastSelection.Value).sqrMagnitude < Tolerance * Tolerance)) return;

            var best = Best(Track, enemy.position, !Leading && Farthest);
            if (!best) return;
            nextSelection = now + 1f;
            lastSelection = enemy.position;
            var destination = Leading ? Lead(best, enemy.position) : best;
            if (Destination == destination) return;
            Destination = destination;
            bool ahead = Distance(Destination, true) <= Distance(Destination, false);
            if (ahead != forward && !Waiting && Track != destination && passed && Track.GetNextInDir(ahead) == passed)
            {
                Track = passed;
                segmentStart = owner.transform.position;
            }
            forward = ahead;
        }

        private void ContinuePatrol()
        {
            var next = Track.GetNextInDir(forward);
            if (!Valid(next))
            {
                forward = !forward;
                next = Track.GetNextInDir(forward);
            }
            visited.Clear();
            visited.Add(Track);
            for (; Valid(next) && visited.Add(next); next = next.GetNextInDir(forward))
                Destination = next;
        }

        internal Vector3 ClosestPoint(Vector3 position)
        {
            if (!Track) return position;
            Vector3 segment = Node.position - segmentStart;
            if (segment.sqrMagnitude < .000001f) return position;
            return segmentStart + Vector3.Project(position - segmentStart, segment);
        }

        private void Plan(Vector3 to, bool roam)
        {
            legs.Clear();
            if (Mode != Movement.Strider || Router?.Invoke(to, roam) is not { } route) return;
            foreach (var point in route) legs.Enqueue(point);
        }

        // nobody gave it a path but it wants to be over there.
        internal void Roam(Vector3 to)
        {
            if (Active || legs.Count > 0 && (to - roamGoal).sqrMagnitude < 16f) return;
            roamGoal = to;
            Plan(to, true);
        }

        internal void Halt()
        {
            if (!Active) legs.Clear();
        }

        internal Vector3 StepStrider(float speed, float height, float dt)
        {
            if (Suspended || dt <= 0f) return Vector3.zero;
            var root = owner.transform;
            Vector3 at = root.position;
            Vector3 delta = Vector3.zero;
            while (legs.Count > 0)
            {
                delta = legs.Peek() - at;
                delta.y = 0f;
                if (delta.magnitude > 10f * Maps.Source.SourceBsp.Units) break;
                legs.Dequeue();
                delta = Vector3.zero;
            }
            if (legs.Count == 0 && Active) delta = Goal - at;
            delta.y = 0f;
            Quaternion facing = root.rotation;
            if (delta.sqrMagnitude > .0001f)
                facing = Quaternion.RotateTowards(facing, Quaternion.LookRotation(delta), 10f * dt);
            Vector3 velocity = Vector3.ClampMagnitude(delta / dt, speed);
            at += velocity * dt;
            at.y = Mathf.MoveTowards(at.y, height, 75f * Maps.Source.SourceBsp.Units * dt);
            root.SetPositionAndRotation(at, facing);
            return velocity;
        }

        internal Vector3 FlightTarget(float travel)
        {
            Vector3 origin = owner.transform.position;
            Vector3 to = Goal - origin;
            float remaining = travel - to.magnitude;
            if (remaining <= 0f) return origin + Vector3.ClampMagnitude(to, travel);
            if (!Track || Waiting || Track == Destination) return Goal;
            var next = Track.GetNextInDir(forward);
            if (!Valid(next)) return Goal;
            Vector3 outgoing = (next.transform.position - Track.transform.position).normalized;
            Vector3 incoming = (Track.transform.position - segmentStart).normalized;
            return Goal + outgoing * (remaining * Mathf.Clamp01(Vector3.Dot(outgoing, incoming)));
        }

        internal void Advance(float now, Transform enemy = null)
        {
            if (!Active || !Steering) return;
            Vector3 delta = owner.transform.position - Node.position;
            if (Mode is Movement.Strider or Movement.Ground) delta.y = 0;
            bool arrived = delta.sqrMagnitude <= Tolerance * Tolerance;
            int start = revision;
            if (Corner)
            {
                if (!Waiting)
                {
                    if (!arrived) return;
                    var point = Corner;
                    Waiting = true;
                    resume = point.Wait < 0 ? float.PositiveInfinity : now + point.Wait;
                    point.Pass(owner);
                    if (start != revision || !Corner) return;
                }
                if (now < resume) return;
                SetCorner(Corner.GetNextPathCorner());
                Waiting = false;
                return;
            }

            if (!Valid(Track)) return;
            if (Mode == Movement.Track)
            {
                SelectDestination(enemy, now);
                Vector3 to = Track.transform.position - ClosestPoint(owner.transform.position);
                arrived = to.sqrMagnitude <= Tolerance * Tolerance ||
                    Vector3.Dot(to, Track.transform.position - segmentStart) < 0f;
            }
            if (!arrived && !Waiting) return;

            if (passed != Track)
            {
                passed = Track;
                Speed = Track.Speed;
                segmentStart = Track.transform.position;
                Track.Pass(owner);
                if (start != revision || !Track) return;
            }
            if (Track == Destination)
            {
                forced = false;
                if (Patrol) ContinuePatrol();
                if (Track == Destination) { Waiting = true; return; }
            }
            var next = Track.GetNextInDir(forward);
            if (Mode == Movement.Track && !Valid(next)) { Waiting = true; return; }
            Track = Valid(next) ? next : null;
            Waiting = false;
        }
    }
}
