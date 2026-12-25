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

using System.Collections;
using System.Collections.Generic;
using GPhys.Types.Objects.BossNPCs;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcBigMamaEncounter : MonoBehaviour
    {
        private GoldSrcEntityIO io;
        private BigMama boss;
        private NavMeshAgent agent;
        private Animator animator;
        private PlayableGraph graph;
        private bool fighting;
        private float phaseHealth;
        private readonly GoldSrcWalkMotor motor = new(32f * GoldSrcBsp.UnitsToMetres, 98f * GoldSrcBsp.UnitsToMetres);
        // what valve moves her with is only 64 tall. her head goes through the odd doorway, there too.
        private readonly GoldSrcWalkMotor air = new(32f * GoldSrcBsp.UnitsToMetres, 64f * GoldSrcBsp.UnitsToMetres);
        private bool reached;

        internal void Begin(GoldSrcEntityIO entityIo, BigMama npc, GoldSrcActor firstNode)
        {
            io = entityIo;
            boss = npc;
            boss.BspEncounter = true;
            boss.disableThinking = true;
            boss.BspDamageApplied = AdvanceWhenDefeated;
            StartCoroutine(Follow(firstNode));
        }

        private IEnumerator Follow(GoldSrcActor node)
        {
            yield return null;
            if (!boss) yield break;
            agent = boss.GetComponent<NavMeshAgent>();
            animator = boss.GetComponentInChildren<Animator>(true);
            if (agent)
            {
                agent.updateRotation = false;
                agent.updatePosition = false;
                if (agent.isOnNavMesh) agent.isStopped = true;
            }
            var visited = new HashSet<GoldSrcActor>();
            bool jumped = false;
            while (boss && !boss.IsDead && boss.gameObject.activeInHierarchy && node && !node.Removed && visited.Add(node))
            {
                var entity = node.Entity;
                // BIG_AE_JUMP_FORWARD. always the same throw whatever the next node is, she walks the rest once she lands.
                if (jumped) yield return Fly((Vector3.ProjectOnPlane(boss.transform.forward, Vector3.up).normalized * 200f + Vector3.up * 500f) * GoldSrcBsp.UnitsToMetres);
                if (!boss || boss.IsDead) yield break;
                yield return Animate(entity.Get("presequence"));
                int retries = 0;
                do
                {
                    yield return MoveTo(node.transform.position, entity.HasFlag(1),
                        Mathf.Max(.12f, entity.Number("radius", 24f) * GoldSrcBsp.UnitsToMetres));
                    if (!reached && boss && !boss.IsDead)
                    {
                        if (++retries == 8)
                            Log.Warn($"[GoldSrc] Big Mama is blocked before '{entity.Get("targetname")}' at {boss.transform.position}.");
                        yield return new WaitForSeconds(.4f);
                    }
                }
                while (!reached && boss && !boss.IsDead && boss.gameObject.activeInHierarchy && node && !node.Removed);
                if (!boss || boss.IsDead) yield break;
                if (!reached) yield break;
                if (entity.Get("angle").Length != 0 || entity.Get("angles").Length != 0)
                    boss.transform.rotation = Quaternion.Euler(0f, node.transform.eulerAngles.y, 0f);
                string arrival = entity.Get("reachsequence");
                jumped = arrival == "jump";
                yield return Animate(arrival);
                io.Send(entity.Get("reachtarget"), GoldSrcUse.Toggle, boss.gameObject, node);
                float delay = Mathf.Max(0f, entity.Number("reachdelay"));
                if (delay > 0f) yield return new WaitForSeconds(delay);
                if (!boss || boss.IsDead || !boss.gameObject.activeInHierarchy) yield break;

                phaseHealth = entity.Number("health") * 1.5f; // sk_bigmomma_health_factor2
                if (phaseHealth > 0f)
                {
                    boss.maxHealth = phaseHealth;
                    boss.SetHealth(phaseHealth);
                    fighting = true;
                    boss.disableThinking = false;
                    while (fighting && boss && !boss.IsDead && boss.gameObject.activeInHierarchy) yield return null;
                    if (!boss || boss.IsDead) yield break;
                    boss.disableThinking = true;
                }
                var next = io.Find(entity.Get("target"));
                if (next && next.Entity.Get("target").Length == 0 && next.Entity.Number("radius") is > 0f and <= 2f) yield break;
                node = next;
            }
        }

        private void AdvanceWhenDefeated()
        {
            if (!boss || boss.CurrentHealth > 0f) return;
            boss.SetHealth(1f);
            fighting = false;
        }

        private IEnumerator Fly(Vector3 velocity)
        {
            const float step = 1f / 32f, gravity = 800f * GoldSrcBsp.UnitsToMetres;
            var arc = new List<Vector3> { boss.transform.position };
            bool landed = false;
            while (!landed && arc.Count < 160)
            {
                var from = arc[arc.Count - 1];
                var move = (velocity + Vector3.down * (gravity * step * .5f)) * step;
                velocity += Vector3.down * (gravity * step);
                if (move.y < 0f && Floor(from, move, out var ground))
                {
                    arc.Add(ground);
                    landed = true;
                }
                else if (air.Clear(boss.transform, from, from + move)) arc.Add(from + move);
                else
                {
                    // into a wall. keep going up or down it.
                    velocity.x = velocity.z = 0f;
                    move.x = move.z = 0f;
                    if (air.Clear(boss.transform, from, from + move)) arc.Add(from + move);
                    else if (move.y > 0f) velocity.y = 0f;
                    else break;
                }
            }
            if (!landed)
            {
                Log.Warn($"[GoldSrc] Big Mama has nowhere to land from {arc[0]}.");
                yield break;
            }
            boss.BspTravelling = true;
            for (float time = 0f; time < arc.Count - 1; time += Time.deltaTime / step)
            {
                int i = (int)time;
                boss.transform.position = Vector3.Lerp(arc[i], arc[i + 1], time - i);
                yield return null;
                if (!boss || boss.IsDead || !boss.gameObject.activeInHierarchy) yield break;
            }
            boss.transform.position = arc[arc.Count - 1];
            boss.BspTravelling = false;
            if (agent && agent.isOnNavMesh) agent.nextPosition = boss.transform.position;
        }

        private bool Floor(Vector3 from, Vector3 move, out Vector3 point)
        {
            point = default;
            float closest = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(from + new Vector3(move.x, .3f, move.z), Vector3.down, .3f - move.y,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                // monster clips are triggers so players can walk through them, but she stands on the one over the web.
                if (hit.collider.isTrigger && !(hit.collider.GetComponentInParent<GoldSrcActor>() is { Removed: false } clip &&
                    clip.Entity.ClassName == "func_monsterclip")) continue;
                if (hit.distance >= closest || hit.normal.y < .68f || hit.collider.transform.IsChildOf(boss.transform) ||
                    hit.collider.gameObject.scene != boss.gameObject.scene) continue;
                closest = hit.distance;
                point = hit.point;
            }
            return !float.IsPositiveInfinity(closest);
        }

        // the navmesh leaves monster clips out, and the whole web she fights on is one.
        private bool FloorAllTheWay(Vector3 from, Vector3 to)
        {
            int steps = Mathf.CeilToInt(Vector3.Distance(from, to) / .4f);
            for (int i = 0; i <= steps; i++)
                if (!Floor(Vector3.Lerp(from, to, i / Mathf.Max(1f, steps)), Vector3.down * .35f, out _)) return false;
            return true;
        }

        private IEnumerator MoveTo(Vector3 position, bool run, float radius)
        {
            // the web goes out from under her at the end.
            if (!Floor(boss.transform.position + Vector3.up, Vector3.down * 2f, out _)) yield return Fly(Vector3.zero);
            if (!boss || boss.IsDead) yield break;
            reached = Vector3.Distance(boss.transform.position, position) <= radius;
            if (reached) yield break;
            var origin = boss.transform.position;
            Vector3[] corners = null;
            if (motor.Clear(boss.transform, origin, position) && Mathf.Abs(position.y - origin.y) <= .6f &&
                NavMesh.SamplePosition(origin, out var from, .85f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(position, out var target, .85f, NavMesh.AllAreas) &&
                !NavMesh.Raycast(from.position, target.position, out _, NavMesh.AllAreas))
                corners = new[] { target.position };
            corners ??= motor.Route(origin, position, 1.6f);
            if (corners == null && Mathf.Abs(position.y - origin.y) <= .6f && motor.Clear(boss.transform, origin, position) && FloorAllTheWay(origin, position))
                corners = new[] { position };
            if (corners == null || corners.Length == 0 ||
                Vector3.Distance(corners[corners.Length - 1], position) > Mathf.Max(radius, .8f)) yield break;
            boss.BspTravelling = true;
            boss.moveType = run ? BigMama.MoveType.Run : BigMama.MoveType.Walk;
            float speed = Mathf.Max(.2f, run ? boss.RunSpeed : boss.WalkSpeed);
            float velocity = 0f;
            for (int i = 0; i < corners.Length; i++)
            {
                // the route is for somebody 10 units wide and she is 32, so she can't get right up to its corners.
                float stop = i == corners.Length - 1 ? radius : 24f * GoldSrcBsp.UnitsToMetres;
                var corner = corners[i];
                float closest = float.PositiveInfinity, stuck = 0f;
                while (boss && !boss.IsDead && boss.gameObject.activeInHierarchy && Vector3.Distance(boss.transform.position, corner) > stop)
                {
                    Vector3 heading = Vector3.ProjectOnPlane(corner - boss.transform.position, Vector3.up);
                    if (heading.sqrMagnitude > .001f)
                        boss.transform.rotation = Quaternion.RotateTowards(boss.transform.rotation, Quaternion.LookRotation(heading), Time.deltaTime * 270f);
                    velocity = Mathf.MoveTowards(velocity, speed, speed * 4f * Time.deltaTime);
                    var next = Vector3.MoveTowards(boss.transform.position, corner, velocity * Time.deltaTime);
                    float left = Vector3.Distance(boss.transform.position, corner);
                    if (left < closest - .02f) (closest, stuck) = (left, 0f);
                    else stuck += Time.deltaTime;
                    if (stuck > .5f || !Slide(boss.transform.position, ref next))
                    {
                        boss.BspTravelling = false;
                        yield break;
                    }
                    // the route cuts straight between corners, through any bump on the way.
                    if (Floor(next + Vector3.up * .7f, Vector3.down * 1.7f, out var ground)) next.y = ground.y;
                    boss.transform.position = next;
                    if (agent && agent.isOnNavMesh) agent.nextPosition = boss.transform.position;
                    yield return null;
                }
            }
            if (boss)
            {
                boss.BspTravelling = false;
                reached = Vector3.Distance(boss.transform.position, position) <= Mathf.Max(radius, .12f) ||
                    Vector3.Distance(boss.transform.position, corners[corners.Length - 1]) <= radius;
            }
        }

        private bool Slide(Vector3 from, ref Vector3 next)
        {
            for (int i = 0; i < 3; i++)
            {
                if (motor.Clear(boss.transform, from, next, out var wall)) return true;
                wall.y = 0f;
                if (wall.sqrMagnitude < .001f) return false;
                next = from + Vector3.ProjectOnPlane(next - from, wall.normalized) + wall.normalized * .002f;
            }
            return false;
        }

        private IEnumerator Animate(string name)
        {
            if (name.Length == 0 || !animator) yield break;
            var clip = GoldSrcNpcScripts.FindClip(boss, animator, name);
            if (!clip) yield break;
            graph = PlayableGraph.Create("BSP Big Mama node animation");
            var output = AnimationPlayableOutput.Create(graph, "Big Mama", animator);
            output.SetSourcePlayable(AnimationClipPlayable.Create(graph, clip));
            graph.Play();
            yield return new WaitForSeconds(clip.length);
            if (graph.IsValid()) graph.Destroy();
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            if (graph.IsValid()) graph.Destroy();
            if (boss) boss.BspDamageApplied = null;
        }
    }
}
