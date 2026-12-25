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
        private readonly Dictionary<GNPC, Actor> npcActors = new();

        private AiClass? Classify(Actor actor)
        {
            if (SourceGameHooks.LiveClass(actor.Npc) is AiClass live) return live;
            return actor.Entity.Kind switch
            {
                "npc_enemyfinder" or "npc_enemyfinder_combinecannon" => EnemyFinderClass(actor),
                "npc_citizen" => globals.GetValueOrDefault("gordon_precriminal") == 1 ||
                    globals.GetValueOrDefault("citizens_passive") == 1 ? AiClass.CitizenPassive : AiClass.PlayerAlly,
                "npc_barney" or "npc_alyx" or "npc_eli" or "npc_kleiner" or "npc_mossman" or "npc_gman" or
                    "npc_dog" or "npc_magnusson" or "npc_monk" => AiClass.PlayerAllyVital,
                "npc_odessa" => AiClass.PlayerAlly,
                "npc_vortigaunt" => actor.Entity.Keys.Number("GameEndAlly") != 0 ? AiClass.PlayerAllyVital : AiClass.Vortigaunt,
                "npc_metropolice" => AiClass.Metropolice,
                "npc_turret_floor" when actor.Entity.HasFlag(512) => AiClass.PlayerAlly,
                "npc_rollermine" when actor.Entity.HasFlag(65536) => AiClass.HackedRollermine,
                "npc_combine_s" or "npc_strider" or "npc_rollermine" or "npc_turret_ceiling" or
                    "npc_turret_floor" or "npc_turret_ground" => AiClass.Combine,
                "npc_hunter" => AiClass.CombineHunter,
                "npc_combinegunship" or "npc_combinedropship" or "npc_helicopter" => AiClass.CombineGunship,
                "npc_combine_camera" => AiClass.Military,
                "npc_cscanner" or "npc_clawscanner" => AiClass.Scanner,
                "npc_manhack" => AiClass.Manhack,
                "npc_stalker" => AiClass.Stalker,
                "npc_antlion" or "npc_antlionguard" or "npc_ichthyosaur" => AiClass.Antlion,
                "npc_barnacle" => AiClass.Barnacle,
                "npc_bullseye" or "bullseye_strider_focus" => AiClass.Bullseye,
                "npc_crow" or "npc_pigeon" or "npc_seagull" => AiClass.EarthFauna,
                "npc_headcrab" or "npc_headcrab_fast" or "npc_headcrab_poison" or "npc_headcrab_black" => AiClass.Headcrab,
                "npc_zombie" or "npc_zombie_torso" or "npc_poisonzombie" or "npc_fastzombie" or
                    "npc_fastzombie_torso" or "npc_zombine" => AiClass.Zombie,
                "npc_breen" or "npc_missiledefense" or "npc_antlion_grub" or "combine_mine" or "bounce_bomb" or "combine_bouncemine" => AiClass.None,
                _ => (actor.Logic as Mob)?.Class
            };
        }

        private sealed class Rule
        {
            internal Actor Owner, Only;
            internal string Subject, Target;
            internal int Disposition;
            internal bool Reciprocal;
            internal float RadiusSquared;
            internal Vector3 Origin;
            internal GameObject Activator;
            private readonly HashSet<Actor> subjects = new();

            private bool Selects(string selector, Actor actor)
            {
                if (selector.Equals("!activator", StringComparison.OrdinalIgnoreCase))
                    return Activator && actor != null && (Activator == actor.Object || actor.Npc && Activator == actor.Npc.gameObject);
                if (actor == null) return Match(selector, "player") || Match(selector, "!player");
                return Match(selector, actor.Entity.Kind) || Match(selector, actor.Entity.Keys.Get("targetname"));
            }

            internal void Include(Actor actor)
            {
                if (Only != null || (!actor.Npc && actor.Logic is not Mob && !IsEnemyFinder(actor.Entity.Kind)) || !Selects(Subject, actor)) return;
                var pose = actor.Npc ? actor.Npc.transform : actor.Object.transform;
                if (RadiusSquared == 0 || (pose.position - Origin).sqrMagnitude <= RadiusSquared)
                    subjects.Add(actor);
            }

            internal bool Applies(Actor from, Actor to) =>
                (Only != null ? Only == from : subjects.Contains(from)) && Selects(Target, to) ||
                Reciprocal && (to == null ? Selects(Subject, null) : subjects.Contains(to)) && Selects(Target, from);
        }

        private void Relationship(Actor owner, int disposition, GameObject activator = null)
        {
            var keys = owner.Entity.Keys;
            string subject = keys.Get("subject"), target = keys.Get("target");
            if (subject.Length == 0 || target.Length == 0) return;
            float radius = keys.Number("radius") * SourceBsp.Units;
            SetRule(new Rule
            {
                Owner = owner, Subject = subject, Target = target, Disposition = disposition,
                RadiusSquared = radius * radius, Origin = owner.Object.transform.position,
                Reciprocal = keys.Number("Reciprocal") != 0, Activator = activator
            });
        }

        private void SetRule(Rule rule)
        {
            rules.RemoveAll(old => old.Owner == rule.Owner && old.Target.Equals(rule.Target, StringComparison.OrdinalIgnoreCase));
            foreach (var actor in mapNpcs) rule.Include(actor);
            foreach (var finder in enemyFinders) rule.Include(finder.Actor);
            foreach (var logic in logics) rule.Include(logic.Actor);
            rules.Add(rule);
        }

        // null keeps the npc's normal targeting for non-map actors and gphys-only classes.
        private bool? AllowedTarget(Actor actor, Transform target)
        {
            if (!actor.Enabled || actor.Removed || !target || actor.Npc && target == actor.Npc.transform) return false;
            Actor other = null;
            bool player = IsLocalPlayer(target.gameObject) || target == GNPC.GlobalGorillaTransform;
            if (!player)
            {
                var npc = target.GetComponentInParent<GNPC>();
                if (!npc || !npcActors.TryGetValue(npc, out other)) return null;
                if (npc.IsDead || other.Removed || other == actor) return false;
            }
            else if (SourceGameHooks.NoTarget) return false;
            if (other != null && IsBullseyeKind(other.Entity.Kind) && !BullseyeAllowsEnemy(other, actor.Npc)) return false;
            string filterName = actor.Entity.Keys.Get("enemyfilter");
            if (filterName.Length != 0 && Find(filterName) is { } filter &&
                !MatchesFilter(filter, target.gameObject, other, player, caller: actor)) return false;

            for (int i = rules.Count - 1; i >= 0; i--)
            {
                var rule = rules[i];
                if (!rule.Applies(actor, other)) continue;
                if (rule.Disposition == 0) break;
                return (Attitude)rule.Disposition is Attitude.Hate or Attitude.Fear;
            }

            var subject = Classify(actor);
            var victim = other == null ? AiClass.Player : Classify(other);
            if (!subject.HasValue || !victim.HasValue) return null;
            if (victim == AiClass.Player && subject is AiClass.Metropolice or AiClass.Scanner &&
                (globals.GetValueOrDefault("gordon_precriminal") == 1 ||
                 subject == AiClass.Metropolice && actor.Entity.Keys.Number("startprecriminal") != 0))
                return false;
            return SourceRelationships.Lookup(subject.Value, victim.Value).Attitude is Attitude.Hate or Attitude.Fear;
        }
    }
}
