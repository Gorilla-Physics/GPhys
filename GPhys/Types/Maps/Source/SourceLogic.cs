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
using System.Globalization;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        // one of these per entity that needs a brain. saves everybody from touching ten files per class.
        internal abstract class Logic
        {
            internal SourceEntityIO Map;
            internal Actor Actor;
            internal bool Activated;

            internal string Kind => Actor.Entity.Kind;
            internal GoldSrc.MapEntity Keys => Actor.Entity.Keys;
            internal bool HasFlag(uint flag) => Actor.Entity.HasFlag(flag);
            internal float Number(string key, float fallback = 0f) => Keys.Number(key, fallback);
            internal bool Alive => !Actor.Removed && !Actor.TemplateOnly && Actor.Object;
            internal Transform Pose => Actor.Object.transform;
            internal void Fire(string output, GameObject activator = null, string value = "") =>
                Map.Fire(Actor, output, activator ? activator : Actor.Object, value, Actor.Object);
            internal void Fire(string output, GameObject activator, float value) =>
                Fire(output, activator, value.ToString(CultureInfo.InvariantCulture));

            internal virtual void Spawn() { }
            internal virtual void Activate() { }
            internal virtual bool Input(string input, string parameter, GameObject activator, GameObject caller) => false;
            internal virtual void Tick() { }
            internal virtual void FixedTick() { }
            internal virtual void Touch(GameObject other, bool player) { }
            internal virtual void EndTouch(GameObject other, bool player) { }
            internal virtual void Removed() { }
            internal virtual void Handled(HandUse use, GameObject player) { }
            internal virtual bool Seated => false;
            internal virtual void Eject() { }
            internal virtual bool TakesHits => false;
            internal virtual bool Hurt(float damage, Hit kind, Vector3 from, GameObject attacker) => false;
        }

        private readonly List<Logic> logics = new();

        private void BindLogic(Actor actor)
        {
            var logic = actor.Entity.Kind == "prop_vehicle_jeep" ? JeepLogic(actor.Entity.Keys.Get("model")) : CreateLogic(actor.Entity.Kind);
            if (logic == null) return;
            logic.Map = this;
            logic.Actor = actor;
            actor.Logic = logic;
            if (logics.Count == 0) ListenForWeapons(true);
            logics.Add(logic);
            logic.Spawn();
            if (logic is Mob) foreach (var rule in rules) rule.Include(actor);
        }

        private static Logic CreateLogic(string kind) => AmbientLogic(kind) ?? MagnussonLogic(kind) ?? SensorLogic(kind) ?? TankLogic(kind) ?? MobLogic(kind) ?? MunitionLogic(kind) ?? VehicleLogic(kind) ??
            PhysicsLogic(kind) ?? MotionLogic(kind) ?? EffectLogic(kind);

        // same moment as CBaseEntity::Activate. everybody is spawned and named by now.
        private void ActivateLogic(IEnumerable<Actor> group)
        {
            foreach (var actor in new List<Actor>(group))
            {
                if (actor.Logic is not { Activated: false } logic || !logic.Alive) continue;
                logic.Activated = true;
                logic.Activate();
            }
        }

        private void TickLogic(bool physics)
        {
            if (physics) RunChores();
            else
            {
                UpdatePuffs(Time.deltaTime);
                UpdateEffects(Time.deltaTime);
            }
            for (int i = logics.Count - 1; i >= 0; i--)
            {
                if (i >= logics.Count) continue;
                var logic = logics[i];
                if (logic.Actor.TemplateOnly) continue;
                if (logic.Actor.Removed || !logic.Actor.Object)
                {
                    RemoveLogic(logic.Actor);
                    continue;
                }
                if (!logic.Activated) continue;
                if (physics) logic.FixedTick();
                else logic.Tick();
            }
        }

        private void RemoveLogic(Actor actor)
        {
            var logic = actor.Logic;
            if (logic == null) return;
            actor.Logic = null;
            logics.Remove(logic);
            logic.Removed();
        }

        private bool closing;
        private void DropAllLogic()
        {
            closing = true;
            ListenForWeapons(false);
            DropPuffs();
            DropEffects();
            foreach (var logic in logics.ToArray()) RemoveLogic(logic.Actor);
        }

        internal Actor FindTarget(string name, GameObject activator = null, GameObject caller = null)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (name.Equals("!activator", StringComparison.OrdinalIgnoreCase)) return ActorOf(activator);
            if (name.Equals("!caller", StringComparison.OrdinalIgnoreCase)) return ActorOf(caller);
            foreach (var actor in FindAll(name)) return actor;
            return null;
        }

        // gEntList.FindEntityByName plus the class name fallback a bunch of entities use.
        internal IEnumerable<Actor> FindAll(string name, bool classes = false)
        {
            if (string.IsNullOrEmpty(name)) yield break;
            foreach (var actor in actors.ToArray())
                if (!actor.Removed && !actor.TemplateOnly && actor.Object &&
                    (Match(name, actor.Entity.Keys.Get("targetname")) || classes && Match(name, actor.Entity.Kind)))
                    yield return actor;
        }

        internal static bool IsPlayerName(string name) =>
            name.StartsWith("!player", StringComparison.OrdinalIgnoreCase) || name.Equals("player", StringComparison.OrdinalIgnoreCase);

        internal static GameObject BodyObject(Actor actor) => actor == null ? null : actor.Npc ? actor.Npc.gameObject : actor.Object;

        internal static Rigidbody BodyOf(Actor actor)
        {
            var obj = BodyObject(actor);
            return obj ? obj.GetComponentInParent<Rigidbody>() ?? obj.GetComponentInChildren<Rigidbody>() : null;
        }

        // brushes and studio props keep source +x on unity right, point entities and npcs keep it on forward.
        private static bool SidewaysModel(Actor actor) => !actor.Npc && actor.Entity.Keys.Get("model").Length > 0;

        internal static Quaternion FacingOf(Actor actor)
        {
            var rotation = BodyObject(actor).transform.rotation;
            return SidewaysModel(actor) ? rotation * Quaternion.AngleAxis(90f, Vector3.up) : rotation;
        }

        internal static void Place(Actor actor, Vector3 position, Quaternion facing)
        {
            if (SidewaysModel(actor)) facing *= Quaternion.AngleAxis(-90f, Vector3.up);
            BodyObject(actor).transform.SetPositionAndRotation(position, facing);
        }

        internal static Vector3 CenterOf(Actor actor)
        {
            if (actor.Npc) return actor.Npc.WorldSpaceCenter();
            var collider = actor.Object.GetComponentInChildren<Collider>();
            if (collider && collider.enabled) return collider.bounds.center;
            var renderer = actor.Object.GetComponentInChildren<Renderer>();
            return renderer ? renderer.bounds.center : actor.Object.transform.position;
        }

        internal GameObject Player => currentPlayer;

        internal Transform PlayerEye
        {
            get
            {
                var camera = Camera.main;
                return camera ? camera.transform : SoundListener;
            }
        }
    }
}
