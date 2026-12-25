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
using System.Linq;
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private void WorldEntityInit(Actor actor)
        {
            string kind = actor.Entity.Kind;
            BindAntlionPoint(actor);
            BindDarknessPoint(actor);
            BindHelicopterZone(actor);
            if (kind == "point_hurt") hurters.Add(actor);
            if (kind == "env_fire") BindFire(actor);
            if (kind == "env_spark") BindSpark(actor);
            if (kind is "env_beam" or "env_laser") InitBeam(actor);
            if (kind is "env_steam" or "env_steamjet") BindSteam(actor);
            if (kind is "logic_autosave" or "logic_active_autosave" or "trigger_autosave") BindAutoSave(actor);
            if (kind == "env_smokestack") BindSmokeStack(actor);
            if (kind == "func_smokevolume") BindSmokeVolume(actor);
            if (kind is "func_dustmotes" or "func_dustcloud") BindDust(actor);
            if (kind == "env_dustpuff") BindDustPuff(actor);
            if (kind == "env_gunfire") BindGunfire(actor);
            if (kind is "water_lod_control" or "env_zoom" or "color_correction" or "env_hudhint" or "game_text" or
                "env_speaker" or "logic_collision_pair" or "env_sun" or "func_areaportal" or "func_areaportalwindow" or
                "func_occluder") BindControl(actor);
            if (kind is "phys_constraint" or "phys_hinge" or "phys_ballsocket" or "phys_slideconstraint" or
                "phys_lengthconstraint" or "phys_pulleyconstraint" or "phys_ragdollconstraint" or
                "phys_constraintsystem") BindConstraint(actor);
            if (kind == "point_tesla") BindTesla(actor);
            if (kind == "env_citadel_energy_core") BindEnergyCore(actor);
            if (IsSoundscape(kind)) soundscapes.Add(actor);
            if (kind == "env_microphone") BindMicrophone(actor);
            if (kind == "shadow_control") BindShadowControl(actor);
            if (kind == "env_global")
            {
                string name = actor.Entity.Keys.Get("globalstate");
                int state = (int)actor.Entity.Keys.Number("initialstate");
                if (name.Length > 0 && actor.Entity.HasFlag(1)) globals.TryAdd(name, state);
                actor.Value = actor.Entity.Keys.Number("GlobalStateCounter", actor.Entity.Keys.Number("counter"));
            }
        }

        private bool WorldEntityInput(Actor actor, string input, string parameter, float number, GameObject activator, Connection source, GameObject caller)
        {
            string kind = actor.Entity.Kind;
            var keys = actor.Entity.Keys;
            if (kind.StartsWith("filter_", StringComparison.Ordinal))
            {
                if (input != "testactivator") return false;
                bool player = activator && IsLocalPlayer(activator);
                var other = activator ? actors.FirstOrDefault(candidate => candidate.Object == activator ||
                    candidate.Npc && candidate.Npc.gameObject == activator) : null;
                Fire(actor, MatchesFilter(actor, activator, other, player, caller: ActorOf(caller)) ? "OnPass" : "OnFail", activator);
                return true;
            }
            if (kind == "math_counter")
            {
                float before = actor.Value;
                float min = keys.Number("min"), max = keys.Number("max");
                switch (input)
                {
                    case "multiply": actor.Value *= number; break;
                    case "divide": if (number != 0f) actor.Value /= number; break;
                    case "sethitmax": keys["max"] = parameter; max = number; break;
                    case "sethitmin": keys["min"] = parameter; min = number; break;
                    default: return false;
                }
                if (max > min)
                {
                    actor.Value = Mathf.Clamp(actor.Value, min, max);
                    if (actor.Value == min && before != min) Fire(actor, "OnHitMin", activator);
                    if (actor.Value == max && before != max) Fire(actor, "OnHitMax", activator);
                }
                Fire(actor, "OutValue", activator, actor.Value.ToString(CultureInfo.InvariantCulture));
                return true;
            }
            if (kind == "logic_timer")
            {
                switch (input)
                {
                    case "refiretime": keys["RefireTime"] = parameter; keys["UseRandomTime"] = "0"; ResetTimer(actor); return true;
                    case "reset": case "resettimer": ResetTimer(actor); return true;
                    case "lowerrandombound": keys["LowerRandomBound"] = parameter; ResetTimer(actor); return true;
                    case "upperrandombound": keys["UpperRandomBound"] = parameter; ResetTimer(actor); return true;
                    case "addtotimer": actor.NextTick += number; return true;
                    case "subtractfromtimer": actor.NextTick -= number; return true;
                }
            }
            if (kind == "env_global")
            {
                string name = keys.Get("globalstate");
                switch (input)
                {
                    case "setcounter":
                        actor.Value = number;
                        globalCounters[name] = (int)number;
                        return true;
                    case "addtocounter":
                        actor.Value += number;
                        globalCounters[name] = (int)actor.Value;
                        return true;
                    case "getcounter":
                        Fire(actor, "Counter", activator, actor.Value.ToString(CultureInfo.InvariantCulture));
                        return true;
                    case "turnon": case "turnoff": case "toggle": case "remove":
                        if (name.Length == 0) return true;
                        int state = globals.GetValueOrDefault(name);
                        globals[name] = input switch
                        {
                            "turnon" => 1,
                            "turnoff" => 0,
                            "remove" => 2,
                            _ => state == 2 ? state : 1 - state
                        };
                        return true;
                }
            }
            if (kind == "point_teleport" && input == "teleport")
            {
                string targetName = keys.Get("target");
                GameObject target = null;
                if (targetName.Equals("!player", StringComparison.OrdinalIgnoreCase) || targetName.Equals("player", StringComparison.OrdinalIgnoreCase))
                    target = currentPlayer ? currentPlayer : GameBindings.PlayerTriggerCollider(gameObject)?.gameObject;
                else if (targetName.Equals("!activator", StringComparison.OrdinalIgnoreCase)) target = activator;
                else
                {
                    var found = Find(targetName);
                    if (found != null) target = found.Npc ? found.Npc.gameObject : found.Object;
                }
                if (target)
                {
                    if (actor.Entity.HasFlag(1) && actors.FirstOrDefault(candidate => candidate.Object == target ||
                        candidate.Npc && candidate.Npc.gameObject == target) is { } homeActor && homeActor.Object)
                    {
                        var parent = homeActor.Object.transform.parent;
                        Vector3 home = parent ? parent.TransformPoint(homeActor.Home) : homeActor.Home;
                        GameBindings.Teleport(target, home, actor.Object.transform.rotation);
                    }
                    else GameBindings.Teleport(target, actor.Object.transform.position, actor.Object.transform.rotation);
                }
                return true;
            }
            if (kind == "point_hurt")
            {
                switch (input)
                {
                    case "hurt": HurtPoint(actor, activator ?? actor.Object); return true;
                    case "turnon": actor.Enabled = true; actor.NextTick = Time.time + keys.Number("DamageDelay", 1f); return true;
                    case "turnoff": actor.Enabled = false; return true;
                    case "toggle": actor.Enabled = !actor.Enabled; return true;
                }
            }
            switch (kind)
            {
                case "env_message" when input == "showmessage":
                    Fire(actor, "OnShowMessage", activator);
                    return true;
                case "env_fade" when input == "fade":
                    PlaySourceEffect(actor);
                    Fire(actor, "OnBeginFade", activator);
                    return true;
                case "env_shake":
                    if (input is "startshake" or "amplitude" or "frequency")
                    {
                        if (input == "amplitude") keys["amplitude"] = parameter;
                        if (input == "frequency") keys["frequency"] = parameter;
                        if (input == "startshake") PlaySourceEffect(actor);
                        return true;
                    }
                    if (input == "stopshake") return true;
                    break;
                case "env_physimpact":
                    if (input is "explode" or "impact")
                    {
                        PlaySourceEffect(actor);
                        Fire(actor, "OnTrigger", activator);
                        return true;
                    }
                    break;
                case "env_tonemap_controller":
                    return false;
                case "logic_playerproxy":
                    if (input == "requestplayerhealth")
                    {
                        float health = GTHealth.Instance ? GTHealth.Instance.currentHealth : 0f;
                        Fire(actor, "PlayerHealth", activator, health.ToString(CultureInfo.InvariantCulture));
                        return true;
                    }
                    if (input == "setplayerhealth")
                    {
                        if (GTHealth.Instance)
                        {
                            float health = Mathf.Clamp(number, 0f, GTHealth.Instance.maxHealth);
                            GTHealth.Instance.SetHealth(health);
                        }
                        return true;
                    }
                    if (input is "setflashlightslowdrain" or "setflashlightnormaldrain" or "lowerweapon" or
                        "enablecappedphysicsdamage" or "disablecappedphysicsdamage" or "setlocatortargetentity")
                        return true;
                    if (input == "requestammo" || input == "requestammostate")
                    {
                        bool ammo = HEVSuit.Instance && HEVSuit.Instance.currentHoldable != null;
                        Fire(actor, ammo ? "PlayerHasAmmo" : "PlayerHasNoAmmo", activator);
                        return true;
                    }
                    break;
                case "logic_script":
                    if (input == "runscriptcode" || input == "callscriptfunction") return true;
                    break;
                case "ai_speechfilter":
                    if (input == "setidlemodifier") { keys["IdleModifier"] = parameter; return true; }
                    break;
                case "func_combine_ball_spawner": case "point_combine_ball_launcher":
                    if (input is "spawnball" or "launchball" or "fireball" or "launch")
                    {
                        Fire(actor, "OnTrigger", activator);
                        return true;
                    }
                    break;
                case "prop_combine_ball":
                    if (input == "explode")
                    {
                        RemoveActor(actor, activator);
                        return true;
                    }
                    break;
                case "env_headcrabcanister":
                    if (input is "firecanister" or "launch" or "activate")
                    {
                        Fire(actor, "OnLaunch", activator);
                        return true;
                    }
                    break;
            }
            if (kind == "logic_relay" || kind == "logic_multicompare" || kind.StartsWith("math_", StringComparison.Ordinal) ||
                kind.StartsWith("logic_", StringComparison.Ordinal) || kind.StartsWith("env_", StringComparison.Ordinal) ||
                kind.StartsWith("point_", StringComparison.Ordinal))
                return false;
            return false;
        }

        private void PlaySourceEffect(Actor actor)
        {
            var entity = new MapEntity();
            foreach (var pair in actor.Entity.Keys) entity[pair.Key] = pair.Value;
            entity["classname"] = actor.Entity.Kind;
            GameBindings.PlayMapEffect(entity, actor.Object.transform.position);
        }

        private void HurtPoint(Actor actor, GameObject activator)
        {
            var keys = actor.Entity.Keys;
            float radius = keys.Number("DamageRadius", 256f) * SourceBsp.Units;
            float damage = keys.Number("Damage", 5f);
            string targetName = keys.Get("DamageTarget");
            Vector3 origin = actor.Object.transform.position;
            if (activator && targetName.Length == 0 && activator == currentPlayer && IsLocalPlayer(activator))
            {
                if (GTHealth.Instance && Vector3.Distance(origin, activator.transform.position) <= radius)
                    GameBindings.Hurt(activator, damage);
            }
            else if (currentPlayer && targetName.Length == 0 && Vector3.Distance(origin, currentPlayer.transform.position) <= radius)
                GameBindings.Hurt(currentPlayer, damage);
            else if (currentPlayer && targetName.Length > 0 && (targetName.Equals("!player", StringComparison.OrdinalIgnoreCase) || Match(targetName, "player")))
                GameBindings.Hurt(currentPlayer, damage);
            foreach (var candidate in mapNpcs.ToArray())
            {
                var npc = candidate.Npc;
                if (!npc || npc.IsDead) continue;
                if (targetName.Length > 0 && !Match(targetName, candidate.Entity.Keys.Get("targetname")) &&
                    !Match(targetName, candidate.Entity.Kind) && candidate.Object != activator && npc.gameObject != activator) continue;
                if (targetName.Length == 0 && Vector3.Distance(origin, npc.transform.position) > radius) continue;
                npc.TakeDamage(damage);
                Fire(candidate, "OnDamaged", activator);
            }
            foreach (var candidate in actors.ToArray())
            {
                if (candidate.Removed || candidate == actor || !candidate.Object) continue;
                if (targetName.Length > 0 && !Match(targetName, candidate.Entity.Keys.Get("targetname")) &&
                    !Match(targetName, candidate.Entity.Kind) && candidate.Object != activator) continue;
                if (targetName.Length == 0 && Vector3.Distance(origin, candidate.Object.transform.position) > radius) continue;
                Input(candidate, "Hurt", "", activator);
            }
        }
    }

}
