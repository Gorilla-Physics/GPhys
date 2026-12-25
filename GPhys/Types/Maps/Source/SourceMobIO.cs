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
using System.Collections;
using System.Collections.Generic;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        internal enum Hit { Bullet, Blast, Burn, Generic }

        private static Logic MobLogic(string kind) => kind switch
        {
            "npc_sniper" or "proto_sniper" => new Sniper(),
            "npc_furniture" or "monster_furniture" => new ModelMob(ModelMob.Role.Furniture),
            "monster_generic" => new ModelMob(ModelMob.Role.Generic),
            "npc_puppet" => new ModelMob(ModelMob.Role.Puppet),
            "npc_advisor" => new Advisor(),
            _ => null
        };

        // hl2 npcs that only make sense inside a map. no prefab, no spawn menu entry, just a brain on the entity.
        internal abstract class Mob : Logic
        {
            protected float Health = 1f, ViewCone = .5f, LookDistance = 2048f * SourceBsp.Units;
            protected Transform Enemy;
            protected bool NewEnemy, EnemyDied;
            private float nextLook;
            private Transform remembered;
            internal Transform CurrentEnemy => Enemy;
            internal float CurrentHealth => Health;
            internal virtual AiClass Class => AiClass.None;
            internal virtual Vector3 Eyes => CenterOf(Actor);
            internal Vector3 Facing => FacingOf(Actor) * Vector3.forward;
            protected Transform[] Self => new[] { Pose };
            internal override bool TakesHits => Alive && Health > 0f;

            protected virtual float Priority(Transform target)
            {
                var victim = Map.Player && target == Map.Player.transform ? AiClass.Player :
                    target.GetComponentInParent<GNPC>() is { } npc && Map.npcActors.TryGetValue(npc, out var other) ? Map.Classify(other) : null;
                return victim.HasValue ? SourceRelationships.Lookup(Class, victim.Value).Priority : 0f;
            }

            protected virtual bool InView(Transform target) =>
                Vector3.Dot((Map.EyesOf(target) - Eyes).normalized, Facing) > ViewCone;

            protected virtual bool Sees(Transform target) => Map.SeesTarget(Eyes, Map.EyesOf(target), target, Self);

            protected bool Hates(Transform target) => target && Map.TargetAlive(target) && Map.AllowedTarget(Actor, target) == true;

            protected virtual bool Notices(Transform target) =>
                Hates(target) && Vector3.Distance(Eyes, target.position) <= LookDistance && InView(target) && Sees(target);

            // BestEnemy. meanest first, then whoever's closest.
            protected void Look()
            {
                if (Time.time < nextLook) return;
                nextLook = Time.time + .1f;
                Transform best = null;
                float rank = float.NegativeInfinity, nearest = float.PositiveInfinity;
                Consider(Map.Player ? Map.Player.transform : null);
                foreach (var other in Map.mapNpcs)
                    if (other.Npc && !other.Npc.IsDead && !other.Removed) Consider(other.Npc.transform);
                if (Hates(remembered)) SetEnemy(remembered);
                else if (best && (!Enemy || Priority(best) >= Priority(Enemy))) SetEnemy(best);

                void Consider(Transform target)
                {
                    if (!target || !Notices(target)) return;
                    float priority = Priority(target), distance = Vector3.Distance(Pose.position, target.position);
                    if (priority < rank || priority == rank && distance >= nearest) return;
                    rank = priority;
                    nearest = distance;
                    best = target;
                }
            }

            protected void SetEnemy(Transform target)
            {
                if (Enemy == target) return;
                Enemy = target;
                NewEnemy = target;
            }

            protected void CheckEnemy()
            {
                NewEnemy = EnemyDied = false;
                if (Enemy is null) return;
                if (Enemy && Hates(Enemy)) return;
                EnemyDied = true;
                Enemy = null;
            }

            internal virtual void Hear(int mask, Vector3 at) { }

            internal override bool Hurt(float damage, Hit kind, Vector3 from, GameObject attacker)
            {
                if (!TakesHits || damage <= 0f) return false;
                Health -= damage;
                Fire("OnDamaged", attacker);
                if (attacker && Map.IsLocalPlayer(attacker)) Fire("OnDamagedByPlayer", attacker);
                if (Health <= 0f) Die(kind, attacker);
                return true;
            }

            protected virtual void Die(Hit kind, GameObject attacker)
            {
                Health = 0f;
                Fire("OnDeath", attacker);
                Map.RemoveActor(Actor, attacker);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "sethealth":
                        if (!TryNumber(parameter, out float health)) return true;
                        if (health <= 0f && Health > 0f) Die(Hit.Generic, activator);
                        else Health = health;
                        return true;
                    case "setrelationship": Map.AddRelationshipString(Actor, parameter); return true;
                    case "setenemyfilter": Actor.Entity.Keys["enemyfilter"] = parameter; return true;
                    case "setsquad": Actor.Entity.Keys["squadname"] = parameter; return true;
                    case "wake": Actor.Enabled = true; return true;
                    case "ignite": Hurt(Mathf.Max(1f, Health), Hit.Burn, Pose.position, activator); return true;
                    case "updateenemymemory":
                        remembered = IsPlayerName(parameter) ? Map.Player ? Map.Player.transform : null :
                            BodyObject(Map.FindTarget(parameter, activator, caller)) is { } body && body ? body.transform : null;
                        return true;
                    case "forgetentity": remembered = null; Enemy = null; return true;
                    default: return false;
                }
            }
        }

        // genericmonster.cpp and hl2/npc_puppet.cpp. a model with animations and not one thought in its head.
        internal class ModelMob : Mob
        {
            internal enum Role { Furniture, Generic, Puppet }
            private const uint NotSolid = 1 << 16;
            private readonly Role role;
            private SourceRig rig, lead;
            private Actor target;
            private Transform[] followed;
            private bool scripted;
            internal SourceRig Rig => rig;
            internal bool Busy => scripted;

            internal ModelMob(Role role) => this.role = role;

            internal override void Spawn()
            {
                Health = role switch { Role.Furniture => 1000f, Role.Generic => 8f, _ => 100f };
                if (Keys.Get("health").Length > 0 && Number("health") > 0f) Health = Number("health");
                if (role != Role.Generic || !HasFlag(NotSolid)) return;
                Health = 0f; // takedamage no
                foreach (var part in Pose.GetComponentsInChildren<Collider>()) part.enabled = false;
            }

            internal override void Activate()
            {
                rig = Map.visualGeometry?.Rig(Actor.Object, Keys.Get("model"), (int)Number("skin"));
                if (role == Role.Puppet) Lead(Map.FindTarget(Keys.Get("animationtarget")));
            }

            internal override bool Hurt(float damage, Hit kind, Vector3 from, GameObject attacker)
            {
                // the chair always walks away with 1000 health. science can't explain it.
                if (role == Role.Furniture && Health <= damage) Health = damage + 1000f;
                return base.Hurt(damage, kind, from, attacker);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "disableplayercollision" when role == Role.Furniture: PlayerCollision(false); return true;
                    case "enableplayercollision" when role == Role.Furniture: PlayerCollision(true); return true;
                    case "setanimationtarget" when role == Role.Puppet:
                        if (Map.FindTarget(parameter, activator, caller) is not { } found)
                        {
                            Log.Warn($"[Source] puppet {Keys.Get("targetname")} can't find '{parameter}' to copy.");
                            return true;
                        }
                        Lead(found);
                        Pose.SetParent(BodyObject(found).transform, false);
                        // models face right in here and npcs face forward, so twist it back in line.
                        Pose.SetLocalPositionAndRotation(Vector3.zero, SidewaysModel(found) ? Quaternion.identity : Quaternion.Euler(0, -90f, 0));
                        return true;
                    default: return base.Input(input, parameter, activator, caller);
                }
            }

            private void PlayerCollision(bool on)
            {
                if (!Map.Player) return;
                foreach (var theirs in Map.Player.GetComponentsInChildren<Collider>())
                    foreach (var mine in Pose.GetComponentsInChildren<Collider>())
                        Physics.IgnoreCollision(mine, theirs, !on);
            }

            private void Lead(Actor other)
            {
                target = other;
                followed = null;
                lead = null;
                if (other == null || rig == null) return;
                lead = other.Logic is ModelMob { rig: { } copy } ? copy : null;
                var bones = BodyObject(other).GetComponentsInChildren<Transform>(true);
                followed = new Transform[rig.Bones.Length];
                for (int i = 0; i < followed.Length; i++)
                {
                    string name = rig.Data.Bones[i].Name;
                    followed[i] = Array.Find(bones, bone => bone.name.Equals(name, StringComparison.OrdinalIgnoreCase));
                }
            }

            // c_npc_puppet.cpp merges bones by name. same trick, one frame later at worst.
            internal override void Tick()
            {
                if (followed == null || target == null || target.Removed) return;
                Vector3 shift = Vector3.zero;
                if (Keys.Get("attachmentname") is { Length: > 0 } name && rig.Attachment(name) is { } mine &&
                    (lead ? lead.Attachment(name) : Array.Find(BodyObject(target).GetComponentsInChildren<Transform>(true), bone =>
                        bone.name.Equals(name, StringComparison.OrdinalIgnoreCase))) is { } theirs && theirs)
                    shift = theirs.position - mine.position;
                if (lead)
                {
                    if (!rig.Sequence.Equals(lead.Sequence, StringComparison.OrdinalIgnoreCase)) rig.Play(lead.Sequence);
                    if (Mathf.Abs(Mathf.DeltaAngle(rig.Cycle * 360f, lead.Cycle * 360f)) > 8f) rig.Seek(lead.Cycle);
                    Pose.position += shift;
                    return;
                }
                for (int i = 0; i < followed.Length; i++)
                    if (followed[i]) rig.Bones[i].SetPositionAndRotation(followed[i].position, followed[i].rotation);
            }

            // what a vcd or a script asks for. returns how long it'll take, 0 when the model has no clue.
            internal float Perform(string name)
            {
                name = (name ?? "").Trim();
                if (!rig || name.Length == 0 || !rig.Play(name)) return 0f;
                return Mathf.Max(.01f, rig.Data.Duration(rig.Data.FindSequence(name)));
            }

            private void Idle(string name)
            {
                if (rig && name.Length > 0 && !rig.Sequence.Equals(name, StringComparison.OrdinalIgnoreCase)) rig.Play(name);
            }

            // scripted_sequence for things without legs. it can teleport and turn, walking was never on the table.
            internal IEnumerator Act(Sequence state, GameObject activator)
            {
                var script = state.Script;
                var keys = script.Entity.Keys;
                bool Going() => Alive && script.Object && !script.Removed && Map.scripts.TryGetValue(script, out var now) && now == state;
                while (Going() && scripted) yield return null;
                if (!Going()) yield break;
                scripted = true;
                state.Subject = Actor;
                state.Prop = this;
                int move = (int)keys.Number("m_fMoveTo");
                if (move == 4) Place(Actor, script.Object.transform.position, Quaternion.Euler(0, script.Object.transform.eulerAngles.y, 0));
                else if (move == 5) Place(Actor, Pose.position, Quaternion.Euler(0, script.Object.transform.eulerAngles.y, 0));
                while (Going() && state.Waiting)
                {
                    Idle(keys.Get("m_iszIdle"));
                    yield return null;
                }
                if (!Going()) yield break;
                state.Ready = state.Begun = true;
                Map.Fire(script, "OnBeginSequence", Actor.Object);
                float until = Time.time + Perform(keys.Get("m_iszEntry"));
                while (Going() && Time.time < until) yield return null;
                state.LoopAction = keys.Number("m_bLoopActionSequence") != 0;
                do
                {
                    until = Time.time + Perform(keys.Get("m_iszPlay"));
                    do yield return null;
                    while (Going() && Time.time < until);
                } while (Going() && state.LoopAction);
                if (!Going()) yield break;
                var next = Map.Find(keys.Get("m_iszNextScript"));
                Map.Fire(script, "OnEndSequence", Actor.Object);
                Idle(keys.Get("m_iszPostIdle"));
                if (script.Entity.HasFlag(256) && keys.Get("m_iszPostIdle").Length > 0)
                {
                    state.Waiting = true;
                    while (Going() && state.Waiting) yield return null;
                }
                if (!Going()) yield break;
                Map.ReleaseSequence(state);
                if (!script.Entity.HasFlag(4)) script.Enabled = false;
                Map.Fire(script, "OnPostIdleEndSequence", Actor.Object);
                if (next != null && (next != script || script.Entity.HasFlag(4))) Map.BeginSequence(next, Actor.Object, false);
            }

            internal void Released() => scripted = false;
        }

        private ModelMob ScriptedProp(Actor script)
        {
            string selector = script.Entity.Keys.Get("m_iszEntity").Trim();
            if (selector.Length == 0 || selector[0] == '!') return null;
            float radius = script.Entity.Keys.Number("m_flRadius") * SourceBsp.Units;
            foreach (var actor in FindAll(selector, true))
                if (actor.Logic is ModelMob mob && (radius <= 0f ||
                    Vector3.Distance(actor.Object.transform.position, script.Object.transform.position) <= radius)) return mob;
            return null;
        }

        private static bool mapShot;

        // the player's guns and grenades knocking on the map's door.
        private static event Action<Collider, float, Vector3, Transform> MapHit;
        private static event Action<Vector3, float, float, Transform> MapBoom;
        internal static void WeaponHit(Collider struck, float damage, Vector3 at, Transform shooter)
        {
            if (!mapShot) MapHit?.Invoke(struck, damage, at, shooter);
        }
        internal static void WeaponBlast(Vector3 at, float radius, float damage, Transform shooter) => MapBoom?.Invoke(at, radius, damage, shooter);

        private void ListenForWeapons(bool on)
        {
            MapHit -= OnWeaponHit;
            MapBoom -= OnWeaponBlast;
            MapHands -= OnWeaponHands;
            if (!on) return;
            MapHit += OnWeaponHit;
            MapBoom += OnWeaponBlast;
            MapHands += OnWeaponHands;
        }

        private void OnWeaponHit(Collider struck, float damage, Vector3 at, Transform shooter) =>
            HurtMapActor(struck, damage, shooter ? shooter.gameObject : currentPlayer);

        // the explosion library already threw the bodies and hurt the people.
        private void OnWeaponBlast(Vector3 at, float radius, float damage, Transform shooter) =>
            ExplosionRadiusDamage(null, at, radius / SourceBsp.Units, damage, 0, shooter ? shooter.gameObject : currentPlayer, null, true);
    }
}
