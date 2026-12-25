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
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private sealed class EnemyFinder
        {
            internal Actor Actor;
            internal bool Running, Cannon, HadSight;
            internal float Fov, Min, Max, WideUntil, Seen, NextPoll;
            internal Transform Enemy;
        }

        private readonly List<EnemyFinder> enemyFinders = new();
        private readonly RaycastHit[] enemyFinderHits = new RaycastHit[32];

        private static bool IsEnemyFinder(string kind) => kind is "npc_enemyfinder" or "npc_enemyfinder_combinecannon";

        // npc_enemyfinder.cpp:99-110,159-208,545-566. the finder is a non-solid sensing point.
        private void BindEnemyFinder(Actor actor)
        {
            if (enemyFinders.Exists(item => item.Actor == actor)) return;
            var keys = actor.Entity.Keys;
            var finder = new EnemyFinder
            {
                Actor = actor,
                Running = keys.Number("StartOn") != 0,
                Cannon = actor.Entity.Kind == "npc_enemyfinder_combinecannon",
                Fov = keys.Number("FieldOfView", .5f),
                Min = keys.Number("MinSearchDist") * SourceBsp.Units,
                Max = keys.Number("MaxSearchDist") * SourceBsp.Units
            };
            finder.Fov = finder.Fov < -1 ? .5f : Mathf.Min(1, finder.Fov);
            if (finder.Cannon && Find(keys.Get("snaptoent")) is { } snap && snap.Object)
            {
                var at = snap.Object.TryGetComponent<Collider>(out var collider) ? collider.bounds.center : snap.Object.transform.position;
                actor.Object.transform.position = at + Vector3.up * (8 * SourceBsp.Units);
            }
            enemyFinders.Add(finder);
            foreach (var rule in rules) rule.Include(actor);
            AddRelationshipString(actor, keys.Get("Relationship"));
        }

        private bool EnemyFinderInput(Actor actor, string input, string value)
        {
            var finder = enemyFinders.Find(item => item.Actor == actor);
            if (finder == null) return false;
            switch (input)
            {
                case "starton":
                    if (TryNumber(value, out float start)) actor.Entity.Keys["StartOn"] = start != 0 ? "1" : "0";
                    return true;
                case "turnon": finder.Running = true; finder.NextPoll = 0; return true;
                case "turnoff": finder.Running = false; return true;
                case "wake": actor.Enabled = true; finder.NextPoll = 0; return true;
                case "setrelationship": AddRelationshipString(actor, value); return true;
                case "fieldofview": if (TryNumber(value, out float fov)) finder.Fov = fov; return true;
                case "minsearchdist": if (TryNumber(value, out float min)) finder.Min = min * SourceBsp.Units; return true;
                case "maxsearchdist": if (TryNumber(value, out float max)) finder.Max = max * SourceBsp.Units; return true;
                case "setwidefovforseconds" when finder.Cannon:
                    if (TryNumber(value, out float interval)) finder.WideUntil = Time.time + interval;
                    return true;
                default: return false;
            }
        }

        // npc_enemyfinder.cpp:455-472. derive the finder class from its first non-finder squadmate.
        private AiClass EnemyFinderClass(Actor actor)
        {
            string name = actor.Entity.Keys.Get("squadname");
            if (name.Length != 0)
                foreach (var other in mapNpcs)
                    if (other.Npc && !other.Npc.IsDead && !other.Removed &&
                        name.Equals(other.Entity.Keys.Get("squadname"), StringComparison.OrdinalIgnoreCase) &&
                        Classify(other) is AiClass ai) return ai;
            return actor.Entity.Kind == "npc_enemyfinder_combinecannon" ? AiClass.Combine : AiClass.None;
        }

        // npc_enemyfinder.cpp:295-329,367-394,646-678,733-753.
        internal void UpdateEnemyFinders(float now)
        {
            int count = enemyFinders.Count;
            for (int i = 0; i < count; i++)
            {
                var finder = enemyFinders[i];
                var actor = finder.Actor;
                if (!finder.Running || !actor.Enabled || actor.Removed || !actor.Object || now < finder.NextPoll) continue;
                finder.NextPoll = now + .1f;
                var player = GNPC.GlobalGorillaTransform;
                Transform best = null;
                float distance = float.PositiveInfinity;
                bool wide = now < finder.WideUntil;
                Consider(player, true);
                if (!wide)
                    foreach (var other in mapNpcs)
                        if (other.Npc && !other.Npc.IsDead && !other.Removed) Consider(other.Npc.transform, false);

                bool hadEnemy = !ReferenceEquals(finder.Enemy, null);
                var previous = finder.Enemy;
                if (best)
                {
                    finder.Enemy = best;
                    finder.Seen = now;
                    if (!hadEnemy) Fire(actor, "OnAcquireEnemies", actor.Object);
                    if (!actor.Removed && previous != best) Fire(actor, "OnFoundEnemy", best.gameObject);
                    if (!actor.Removed && previous != best && best == player) Fire(actor, "OnFoundPlayer", best.gameObject);
                    finder.HadSight = true;
                    if (!actor.Removed) ShareFinderEnemy(actor, best);
                }
                else if (hadEnemy)
                {
                    if (finder.HadSight)
                    {
                        finder.HadSight = false;
                        Fire(actor, "OnLostEnemyLOS", previous ? previous.gameObject : actor.Object);
                    }
                    if (!actor.Removed && now - finder.Seen >= (actor.Entity.HasFlag(1u << 18) ? .2f : .5f))
                    {
                        finder.Enemy = null;
                        Fire(actor, "OnLostEnemy", previous ? previous.gameObject : actor.Object);
                        if (!actor.Removed) Fire(actor, "OnLostEnemies", actor.Object);
                    }
                }

                void Consider(Transform target, bool isPlayer)
                {
                    if (!target || AllowedTarget(actor, target) != true) return;
                    var pose = actor.Object.transform;
                    Vector3 delta = target.position - pose.position;
                    float length = delta.magnitude;
                    if (length >= distance || length < finder.Min || finder.Max != 0 && length > finder.Max) return;
                    float fov = wide ? -.5f : finder.Fov;
                    if (fov > -1 && length > .001f && Vector3.Dot(delta / length, pose.forward) < fov) return;
                    if (!isPlayer && finder.Cannon && enemyFinders.Exists(other => other != finder && other.Cannon &&
                        other.Running && !other.Actor.Removed && other.Enemy == target)) return;
                    if (actor.Entity.HasFlag(1u << 16) && FinderOccluded(pose.position, target)) return;
                    best = target;
                    distance = length;
                }
            }
        }

        private bool FinderOccluded(Vector3 from, Transform target)
        {
            Vector3 to = target.TryGetComponent<GNPC>(out var npc) ? npc.EyePosition() : target.position;
            Vector3 delta = to - from;
            int hits = Physics.RaycastNonAlloc(from, delta.normalized, enemyFinderHits, delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                var hit = enemyFinderHits[i].transform;
                if (hit != target && !hit.IsChildOf(target) && !target.IsChildOf(hit)) return true;
            }
            return false;
        }

        private void ShareFinderEnemy(Actor actor, Transform target)
        {
            string name = actor.Entity.Keys.Get("squadname");
            if (name.Length == 0) return;
            foreach (var other in mapNpcs)
            {
                var npc = other.Npc;
                if (!npc || npc.IsDead || other.Removed || !other.Enabled ||
                    !name.Equals(other.Entity.Keys.Get("squadname"), StringComparison.OrdinalIgnoreCase) || EnemyOf(npc) ||
                    AllowedTarget(other, target) != true) continue;
                SetEnemyOf(npc, target);
            }
        }
    }
}
