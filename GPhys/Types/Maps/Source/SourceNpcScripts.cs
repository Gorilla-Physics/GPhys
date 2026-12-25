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
using System.Globalization;
using System.Linq;
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Objects;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private readonly List<Actor> mapNpcs = new();
        private readonly Dictionary<Actor, Sequence> scripts = new(), reservedNpcs = new();
        private readonly Dictionary<string, int> globals = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> missingClips = new(StringComparer.OrdinalIgnoreCase);
        private float nextNpcUpdate;

        private void BindNpc(Actor actor)
        {
            var npc = actor.Npc;
            npc.SpawnFlags = (SpawnFlags)actor.Entity.SpawnFlags;
            if (npc is Objects.AntlionGuard guard)
            {
                guard.m_bInCavern = actor.Entity.Keys.Number("incavern", 0) != 0;
                if (actor.Entity.Keys.Number("allowbark", 0) != 0) guard.InputEnableBark();
                if (actor.Entity.Keys.Number("startburrowed", 0) != 0) guard.SetBurrowed(true);
            }
            ConfigureNpc(actor);
            if (actor.Entity.Kind == "npc_strider") EnsurePath(actor);
            npc.OnDamaged += (damaged, _) =>
            {
                Fire(actor, "OnDamaged", damaged.gameObject);
                NoteDamage(actor);
            };
            npc.OnHalfHealth += damaged => Fire(actor, "OnHalfHealth", damaged.gameObject);
            if (npc is Objects.AntlionGrub grub)
                Objects.AntlionGrub.OnGrubDeath += (dead, attacker) =>
                {
                    if (dead != grub) return;
                    Fire(actor, "OnDeath", dead.gameObject);
                    if (string.Equals(attacker, "player", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(attacker, "localplayer", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(attacker))
                        Fire(actor, "OnDeathByPlayer", dead.gameObject);
                };
            actor.WaitForSight = actor.Entity.HasFlag(1);
            actor.WaitForScript = actor.Entity.HasFlag(128);
            actor.SpawnHealth = actor.Entity.Keys.Number("health", npc.maxHealth);
            npcActors[npc] = actor;
            BindRagdollMagnets(actor);
            npc.SourceMapCanTarget = target => AllowedTarget(actor, target);
            mapNpcs.Add(actor);
            SourceGameHooks.BindFlyer(npc, output => Fire(actor, output, npc.gameObject));
            BindNpcGoals(actor);
            RefreshFollowGoals();
            foreach (var rule in rules) rule.Include(actor);
            RefreshNpc(actor);
            StartCoroutine(ApplySpawnHealth(actor));
            if (IsBullseyeKind(actor.Entity.Kind)) BindBullseye(actor);
        }

        private void ConfigureNpc(Actor actor)
        {
            var keys = actor.Entity.Keys;
            var npc = actor.Npc;
            actor.Commandable = !actor.Entity.HasFlag(1048576);
            if (npc is Objects.AlyxVance alyx)
            {
                if (keys.Number("ShouldHaveEMP", 1) == 0) alyx.GiveEmp(false);
                alyx.Interacted += mine => Fire(actor, "OnFinishInteractWithObject", mine.gameObject);
            }
            if (npc is Objects.FlyingNPCs.CityScanner scanner)
            {
                scanner.m_bShouldInspect = keys.Number("ShouldInspect", 1) != 0;
                scanner.m_bOnlyInspectPlayers = keys.Number("OnlyInspectPlayers") != 0;
                scanner.m_bNeverInspectPlayers = keys.Number("NeverInspectPlayers") != 0;
                scanner.m_bNoLight = keys.Number("SpotlightDisabled") != 0;
                scanner.m_flSpotlightMaxLength = keys.Number("SpotlightLength", 500);
                scanner.m_flSpotlightGoalWidth = Mathf.Min(keys.Number("SpotlightWidth", 100), 102.3f);
            }
            else if (npc is Objects.CombineSoldier combine)
            {
                string model = SourceContent.Normalize(keys.Get("model"));
                if (model.Contains("prisonguard")) combine.StartModel = Objects.CombineSoldier.ModelType.PrisonGuard;
                else if (model.Contains("super_soldier") || model.Contains("elite")) combine.StartModel = Objects.CombineSoldier.ModelType.Elite;
                else if (model.Contains("combine_soldier")) combine.StartModel = Objects.CombineSoldier.ModelType.Soldier;
                string gear = keys.Get("additionalequipment").ToLowerInvariant();
                if (gear.Contains("ar2")) combine.StartWeapon = Objects.CombineSoldier.WeaponType.Ar2;
                else if (gear.Contains("shotgun")) combine.StartWeapon = Objects.CombineSoldier.WeaponType.Shotgun;
                else if (gear.Contains("smg1")) combine.StartWeapon = Objects.CombineSoldier.WeaponType.Smg1;
                combine.Simple = keys.Number("simple") != 0;
                combine.AllowChatter = !actor.Entity.HasFlag(2);
                combine.LookEnabled = !actor.Entity.HasFlag(65536);
                if (keys.Get("numgrenades").Length != 0)
                {
                    float grenades = keys.Number("numgrenades", combine.Grenades);
                    combine.Grenades = grenades >= 999999f ? 9999 : Mathf.Max(0, (int)grenades);
                }
            }
            else if (npc is Objects.Metropolice metro)
            {
                string gear = keys.Get("additionalequipment").ToLowerInvariant();
                if (gear.Contains("stunstick")) metro.StartWeapon = Objects.Metropolice.WeaponType.Stunstick;
                else if (gear.Contains("smg1") || gear.Contains("shotgun")) metro.StartWeapon = Objects.Metropolice.WeaponType.Smg1;
                else if (gear.Contains("pistol")) metro.StartWeapon = Objects.Metropolice.WeaponType.Pistol;
                metro.Simple = actor.Entity.HasFlag(131072);
                metro.AllowChatter = !actor.Entity.HasFlag(1048576) && !actor.Entity.HasFlag(2);
                metro.MidRangeAttack = actor.Entity.HasFlag(33554432);
                metro.WeaponDrawn = keys.Number("weapondrawn") != 0;
                metro.ManhackTossEnabled = !actor.Entity.HasFlag(8388608);
                if (keys.Get("manhacks").Length != 0) metro.Manhacks = Mathf.Clamp((int)keys.Number("manhacks"), 0, 8);
                metro.StartPrecriminal = keys.Number("startprecriminal") != 0;
            }
            else if (npc is Objects.Citizen citizen)
            {
                string model = SourceContent.Normalize(keys.Get("model"));
                bool randomHead = actor.Entity.HasFlag(262144) || actor.Entity.HasFlag(4194304) || actor.Entity.HasFlag(8388608);
                if (citizen.Type == Objects.Citizen.CitizenType.Unique)
                {
                    if (model.StartsWith("models/humans/", StringComparison.Ordinal)) model = model["models/humans/".Length..];
                    if (model.EndsWith(".mdl", StringComparison.Ordinal)) model = model[..^4];
                    citizen.UniqueModel = model.Length == 0 ? null : model;
                    citizen.HeadIndex = -1;
                }
                else if (randomHead) citizen.HeadIndex = -1;
                else
                {
                    int head = Array.FindIndex(Objects.Citizen.RandomHeads, candidate =>
                        model.EndsWith("/" + candidate + ".mdl", StringComparison.OrdinalIgnoreCase));
                    if (head >= 0) citizen.HeadIndex = head;
                }
                string expression = keys.Get("expressiontype").ToLowerInvariant();
                string expressionOverride = keys.Get("expressionoverride").ToLowerInvariant();
                if (expressionOverride.Length != 0) expression = expressionOverride;
                if (expression.Contains("scared")) citizen.Expression = Objects.Citizen.ExpressionType.Scared;
                else if (expression.Contains("normal")) citizen.Expression = Objects.Citizen.ExpressionType.Normal;
                else if (expression.Contains("angry")) citizen.Expression = Objects.Citizen.ExpressionType.Angry;
                else if (expression is "1" or "2" or "3") citizen.Expression = (Objects.Citizen.ExpressionType)int.Parse(expression);
                citizen.Medic = actor.Entity.HasFlag(131072);
                citizen.AmmoResupplier = actor.Entity.HasFlag(524288);
                string gear = keys.Get("additionalequipment").ToLowerInvariant();
                if (gear.Contains("smg1")) citizen.StartWeapon = GPlayerCompanion.WeaponKind.Smg1;
                else if (gear.Contains("ar2")) citizen.StartWeapon = GPlayerCompanion.WeaponKind.Ar2;
                else if (gear.Contains("rpg")) citizen.StartWeapon = GPlayerCompanion.WeaponKind.Rpg;
                else if (gear.Contains("pistol")) citizen.StartWeapon = GPlayerCompanion.WeaponKind.Pistol;
            }
            else if (npc is Objects.Vortigaunt vort)
            {
                vort.canRechargeSuit = keys.Number("armorrechargeenabled", 1f) != 0f;
                vort.healthRegenerateEnabled = keys.Number("healthregenerateenabled", 0f) != 0f;
            }
            else if (npc is Objects.Antlion antlion && keys.Number("ignorebugbait") != 0f)
                antlion.ForceChangeState("ignorebugbait");
            else if (IsBullseyeKind(actor.Entity.Kind))
                ConfigureBullseye(actor);
        }

        private static IEnumerator ApplySpawnHealth(Actor actor)
        {
            yield return null;
            if (actor.Npc && !actor.Npc.IsDead)
            {
                if (actor.Entity.Keys.Get("health").Length != 0 && actor.SpawnHealth > 0)
                {
                    actor.Npc.maxHealth = actor.SpawnHealth;
                    actor.Npc.SetHealth(actor.SpawnHealth);
                }
                actor.SpawnHealth = actor.Npc.CurrentHealth;
            }
        }

        private void RefreshNpc(Actor actor)
        {
            if (!actor.Npc) return;
            actor.Npc.SourceMapBlocksThinking = !actor.Enabled || actor.WaitForScript || actor.WaitForSight ||
                reservedNpcs.ContainsKey(actor) || sceneHolds.ContainsKey(actor) || sceneParticipants.ContainsKey(actor) && !StageBody(actor) || goals.ContainsKey(actor) ||
                actor.Sleep > 0;
            actor.Npc.SourceMapInScene = sceneParticipants.ContainsKey(actor);
        }

        private void StartMapScripts()
        {
            foreach (var actor in actors.ToArray())
            {
                if (actor.Entity.Kind == "ai_relationship" && actor.Entity.Keys.Number("StartActive") != 0)
                    Relationship(actor, (int)actor.Entity.Keys.Number("disposition", 4));
                InitializeSequence(actor);
            }
        }

        private void InitializeSequence(Actor actor)
        {
            if (actor.TemplateOnly || actor.Entity.Kind is not ("scripted_sequence" or "aiscripted_sequence")) return;
            bool named = actor.Entity.Keys.Get("targetname").Length != 0;
            if (actor.Entity.HasFlag(16) || !named) BeginSequence(actor, actor.Object, named);
        }

        private void UpdateMapNpcs()
        {
            UpdateSceneHolds();
            if (Time.time < nextNpcUpdate) return;
            nextNpcUpdate = Time.time + .2f;
            UpdateGoals();
            foreach (var actor in mapNpcs.ToArray())
            {
                if (!actor.Npc || actor.Npc.IsDead) continue;
                UpdateNpcSenses(actor);
                if (!(actor.WaitForSight || actor.WaitForScript)) continue;
                if (actor.WaitForScript && actor.Npc.CurrentHealth < actor.SpawnHealth) actor.WaitForScript = false;
                if (actor.WaitForSight && PlayerSees(actor.Npc)) actor.WaitForSight = false;
                RefreshNpc(actor);
            }
        }

        // 372 lines and most of it is string compares. valve did it with a macro and a dream
        private bool MapScriptInput(Actor actor, string input, string parameter, GameObject activator)
        {
            if (actor.Npc && PassengerInput(actor, input, parameter, activator)) return true;
            string kind = actor.Entity.Kind;
            if (kind is "scripted_sequence" or "aiscripted_sequence")
            {
                switch (input)
                {
                    case "beginsequence": case "start": case "trigger": BeginSequence(actor, activator, false); return true;
                    case "movetoposition": BeginSequence(actor, activator, true); return true;
                    case "cancelsequence": case "cancel": CancelScript(actor, activator); return true;
                    case "scriptplayerdeath":
                        if (actor.Entity.Keys.Number("onplayerdeath") == 1) CancelScript(actor, activator);
                        return true;
                }
            }
            if (kind == "ai_relationship")
            {
                switch (input)
                {
                    case "applyrelationship": Relationship(actor, (int)actor.Entity.Keys.Number("disposition", 4), activator); return true;
                    case "revertrelationship": rules.RemoveAll(rule => rule.Owner == actor); return true;
                    case "reverttodefaultrelationship": Relationship(actor, 0, activator); return true;
                }
            }
            if (actor.Npc)
            {
                var npc = actor.Npc;
                Transform Target(string name)
                {
                    name = (name ?? string.Empty).Trim();
                    if (name.Length == 0) return null;
                    if (name.Equals("!player", StringComparison.OrdinalIgnoreCase) || name.Equals("player", StringComparison.OrdinalIgnoreCase))
                        return GNPC.GlobalGorillaTransform;
                    if (name.Equals("!activator", StringComparison.OrdinalIgnoreCase))
                        return activator ? activator.transform : null;
                    if (name.Equals("!self", StringComparison.OrdinalIgnoreCase)) return npc.transform;
                    var found = Find(name);
                    if (found != null) return found.Npc ? found.Npc.transform : found.Object.transform;
                    return mapNpcs.Where(candidate => candidate.Npc && !candidate.Npc.IsDead &&
                        (Match(name, candidate.Entity.Keys.Get("targetname")) || Match(name, candidate.Entity.Kind)))
                        .Select(candidate => candidate.Npc.transform).FirstOrDefault();
                }
                if (npc is Objects.Barnacle barnacle)
                {
                    switch (input)
                    {
                        case "droptongue": barnacle.InputDropTongue(); return true;
                        case "letgo": barnacle.InputLetGo(); return true;
                        case "setdroptonguespeed":
                            if (TryNumber(parameter, out float speed)) barnacle.InputSetDropTongueSpeed((int)speed);
                            return true;
                    }
                }
                if (npc is Objects.AntlionGuard guard)
                {
                    switch (input)
                    {
                        case "enablebark": guard.InputEnableBark(); return true;
                        case "disablebark": guard.InputDisableBark(); return true;
                        case "enablepreferphysicsattack": guard.InputEnablePreferPhysicsAttack(); return true;
                        case "disablepreferphysicsattack": guard.InputDisablePreferPhysicsAttack(); return true;
                        case "unburrow": guard.InputUnburrow(); return true;
                        case "ragdoll": guard.InputRagdoll(); return true;
                        case "setshovetarget": guard.InputSetShoveTarget(Target(parameter)); return true;
                        case "clearchargetarget": guard.InputClearChargeTarget(); return true;
                        case "setchargetarget":
                            var names = parameter.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                            if (names.Length == 2) guard.InputSetChargeTarget(Target(names[0]), Target(names[1]));
                            return true;
                        case "setcoverfromattack": return true;
                        case "investigatehint": case "stopinvestigating": return true;
                    }
                }
                if (npc is Objects.CombineSoldier combine) switch (input)
                {
                    case "lookon": combine.InputLook(true); return true;
                    case "lookoff": combine.InputLook(false); return true;
                    case "startpatrolling": combine.Patrolling = true; return true;
                    case "stoppatrolling": combine.Patrolling = false; return true;
                    case "throwgrenadeattarget": combine.InputThrowGrenadeAt(Target(parameter)); return true;
                    case "assault": combine.ForceChangeState("Assault"); return true;
                    case "beginrappel": combine.BeginRepel(Target(parameter)?.position ?? combine.transform.position - Vector3.up * 4f); return true;
                }
                if (npc is Objects.Metropolice metro) switch (input)
                {
                    case "enablemanhacktoss": metro.ManhackTossEnabled = true; return true;
                    case "setpolicegoal": metro.InputSetPoliceGoal(parameter); return true;
                    case "activatebaton": metro.InputActivateBaton(); return true;
                    case "lookon": metro.InputLook(true); return true;
                    case "lookoff": metro.InputLook(false); return true;
                    case "startpatrolling": metro.Patrolling = true; return true;
                    case "stoppatrolling": metro.Patrolling = false; return true;
                    case "beginrappel": metro.BeginRepel(Target(parameter)?.position ?? metro.transform.position - Vector3.up * 4f); return true;
                }
                if (npc is Objects.Citizen citizen) switch (input)
                {
                    case "setmedicon": citizen.Medic = true; return true;
                    case "setmedicoff": citizen.Medic = false; return true;
                    case "setammoresupplieron": citizen.AmmoResupplier = true; return true;
                    case "setammoresupplieroff": citizen.AmmoResupplier = false; return true;
                    case "removefromplayersquad":
                        if (citizen.InPlayerSquad) citizen.LeaveSquad();
                        Fire(actor, "OnLeftPlayerSquad", activator);
                        return true;
                    case "setcommandable": actor.Commandable = true; return true;
                    case "startpatrolling": actor.Patrolling = true; return true;
                    case "stoppatrolling": actor.Patrolling = false; return true;
                    case "setexpressionoverride":
                        string expression = parameter.ToLowerInvariant();
                        if (expression.Contains("scared")) citizen.Expression = Objects.Citizen.ExpressionType.Scared;
                        else if (expression.Contains("normal")) citizen.Expression = Objects.Citizen.ExpressionType.Normal;
                        else if (expression.Contains("angry")) citizen.Expression = Objects.Citizen.ExpressionType.Angry;
                        return true;
                }
                if (npc is Objects.Vortigaunt vort)
                {
                    switch (input)
                    {
                        case "enablearmorrecharge": vort.canRechargeSuit = true; return true;
                        case "disablearmorrecharge": vort.canRechargeSuit = false; return true;
                        case "enablehealthregeneration": vort.healthRegenerateEnabled = true; return true;
                        case "disablehealthregeneration": vort.healthRegenerateEnabled = false; return true;
                        case "extractbugbait":
                            vort.currentTarget = Target(parameter);
                            Fire(actor, "OnFinishedExtractingBugbait", activator);
                            return true;
                        case "chargetarget":
                            var charge = Target(parameter);
                            if (charge)
                            {
                                vort.currentTarget = charge;
                                vort.lastKnownTargetPosition = charge.position;
                                vort.ChangeState(Objects.Vortigaunt.State.Chase);
                            }
                            Fire(actor, "OnFinishedChargingTarget", activator);
                            return true;
                        case "turnblue": case "turnblack": case "begincarrynpc": case "endcarryignpc": case "endcarrynpc":
                            return true;
                    }
                }
                if (npc is Objects.Antlion antlion)
                {
                    switch (input)
                    {
                        case "unburrow": antlion.ForceChangeState("unburrow"); return true;
                        case "burrow": antlion.ForceChangeState("burrow"); return true;
                        case "burrowaway": antlion.ForceChangeState("burrowaway"); return true;
                        case "ignorebugbait": antlion.ForceChangeState("ignorebugbait"); return true;
                        case "hearbugbait": antlion.ForceChangeState("hearbugbait"); return true;
                        case "enablejump": antlion.ForceChangeState("enablejump"); return true;
                        case "disablejump": antlion.ForceChangeState("disablejump"); return true;
                        case "fighttoposition":
                            var goal = Target(parameter);
                            if (goal && antlion.TryGetComponent<NavMeshAgent>(out var agent) && agent.isActiveAndEnabled && agent.isOnNavMesh)
                                agent.SetDestination(goal.position);
                            return true;
                    }
                }
                if (npc is Objects.AntlionGrub grub && input == "squash")
                {
                    grub.InputSquash(activator ? activator.name : null);
                    return true;
                }
                if (npc is Objects.Crow crow && input == "flyaway")
                {
                    crow.FlyAway();
                    return true;
                }
                if (input == "disarm" && IsMineKind(actor.Entity.Kind)) return SourceGameHooks.DisarmMine(npc);
                if (npc is Objects.RollerMine mine)
                {
                    if (input == "turnon") { mine.InputTurnOn(); return true; }
                    if (input == "turnoff") { mine.InputTurnOff(); return true; }
                }
                if (npc is Objects.FloorTurret floor)
                {
                    switch (input)
                    {
                        case "enable": floor.Enable(); return true;
                        case "disable": floor.Disable(); return true;
                        case "toggle": floor.Toggle(); return true;
                        case "depleteammo": floor.InputDepleteAmmo(); return true;
                        case "restoreammo": floor.InputRestoreAmmo(); return true;
                        case "selfdestruct": floor.InputSelfDestruct(); return true;
                    }
                }
                if (npc is Objects.CeilingTurret ceiling)
                {
                    switch (input)
                    {
                        case "enable": ceiling.Enable(); return true;
                        case "disable": ceiling.Disable(); return true;
                        case "toggle": ceiling.Toggle(); return true;
                        case "depleteammo": ceiling.ForceChangeState("DepleteAmmo"); return true;
                        case "restoreammo": ceiling.ForceChangeState("RestoreAmmo"); return true;
                    }
                }
                if (npc is Objects.Strider strider)
                {
                    switch (input)
                    {
                        case "startpatrol": strider.ForceChangeState("Patrol"); return true;
                        case "stoppatrol": strider.ForceChangeState("Idle"); return true;
                        case "crouch": case "crouchinstantly": case "stand": case "disablecrouch":
                        case "enablecrouchwalk": case "disablecrouchwalk":
                            strider.MapPosture(input);
                            return true;
                        case "setheight":
                            if (float.TryParse(parameter, NumberStyles.Float, CultureInfo.InvariantCulture, out float height))
                                strider.SetMapHeight(height);
                            return true;
                        case "scalegroundspeed":
                            if (float.TryParse(parameter, NumberStyles.Float, CultureInfo.InvariantCulture, out float scale))
                                strider.ScaleGroundSpeed(scale);
                            return true;
                        case "setcannontarget":
                            var cannonTarget = Target(parameter);
                            if (cannonTarget) strider.SetCannonShootTarget(cannonTarget);
                            return true;
                        case "setminiguntarget":
                            var striderTarget = Target(parameter);
                            if (striderTarget) strider.ForceNotice(striderTarget);
                            return true;
                        case "flickragdoll": strider.ThrowAway(); return true;
                        case "disableminigun": case "enableminigun": case "setminiguntime":
                        case "choosestfarthestpathpoint": case "choosestnearestpathpoint": return true;
                    }
                }
                if (npc is Objects.Hunter hunter)
                {
                    switch (input)
                    {
                        case "followstrider":
                            var followed = Find(parameter);
                            if (followed?.Npc is Objects.Strider followedStrider) hunter.SetEscortTarget(followedStrider);
                            return true;
                        case "setminiguntarget":
                            var hunterTarget = Target(parameter);
                            if (hunterTarget)
                            {
                                hunter.currentTarget = hunterTarget;
                                hunter.ForceChangeState("Hunt");
                            }
                            return true;
                        case "setminiguntime": return true;
                    }
                }
                if (npc is Objects.FlyingNPCs.CityScanner scanner)
                {
                    switch (input)
                    {
                        case "setfollowtarget": case "inspecttargetphoto": case "inspecttargetspotlight":
                            var focus = Target(parameter);
                            if (!focus) return false;
                            actor.Path?.Clear();
                            if (input == "setfollowtarget") scanner.SetFollowTarget(focus);
                            else if (input == "inspecttargetphoto") scanner.InspectTargetPhoto(focus);
                            else scanner.InspectTargetSpotlight(focus);
                            return true;
                        case "equipmine": scanner.EquipMine(); return true;
                        case "deploymine": scanner.DeployMine(); return true;
                        case "disablespotlight": scanner.DisableSpotlight(); return true;
                        case "setflightspeed": return true; // valve never finished this one either
                        case "clearfollowtarget": scanner.ClearFollowTarget(); return true;
                        case "inputshouldinspect": scanner.ShouldInspect(parameter != "0"); return true;
                        case "setdistanceoverride":
                            if (float.TryParse(parameter, NumberStyles.Float, CultureInfo.InvariantCulture, out float range))
                                scanner.SetDistanceOverride(range);
                            return true;
                    }
                }
                if (npc is Objects.FlyingNPCs.ManHack manhack)
                {
                    switch (input)
                    {
                        case "disableswarm": manhack.m_bDoSwarmBehavior = false; return true;
                        case "unpack": return true;
                    }
                }
                if (npc is Objects.GroundTurret ground)
                {
                    switch (input)
                    {
                        case "enable": ground.ForceChangeState("Enable"); return true;
                        case "disable": ground.ForceChangeState("Disable"); return true;
                        case "toggle": ground.ForceChangeState(ground.GetCurrentState() == "Dead" ? "Disable" : "Enable"); return true;
                    }
                }
                if (npc is Objects.CombineCamera camera)
                {
                    switch (input)
                    {
                        case "enable": camera.Enable(); return true;
                        case "disable": camera.Disable(); return true;
                        case "toggle": camera.Toggle(); return true;
                        case "setangry": camera.SetAngry(true); return true;
                        case "setidle": camera.SetAngry(false); return true;
                        case "setdefaulttargetentity": case "settargetentity": return true;
                    }
                }
                switch (input)
                {
                    case "use": case "playeruse":
                        switch (npc)
                        {
                            case Objects.Citizen citizenUse: if (actor.Commandable) citizenUse.CommanderUse(); break;
                            case Objects.BarneyCalhoun barney: barney.CommanderUse(); break;
                            case Objects.AlyxVance alyx: alyx.CommanderUse(); break;
                            case Objects.Vortigaunt vortigaunt: vortigaunt.CommanderUse(); break;
                        }
                        Fire(actor, "OnPlayerUse", activator);
                        return true;
                    case "enable": case "disable":
                        actor.Enabled = input == "enable"; RefreshNpc(actor); return true;
                    case "wake":
                        actor.Enabled = true;
                        actor.Npc.disableThinking = false;
                        if (actor.Sleep > 0) WakeNpc(actor);
                        else RefreshNpc(actor);
                        return true;
                    case "setsquad":
                        actor.Entity.Keys["squadname"] = parameter;
                        npc.LeaveSquad();
                        if (parameter.Length > 0) SetMapSquad(actor, parameter);
                        return true;
                    case "updateenemymemory":
                        var remembered = Target(parameter);
                        if (remembered) SetEnemyOf(npc, remembered);
                        return true;
                    case "setenemyfilter":
                        actor.Entity.Keys["enemyfilter"] = parameter;
                        return true;
                    case "startscripting": actor.WaitForScript = true; RefreshNpc(actor); return true;
                    case "stopscripting": actor.WaitForScript = false; RefreshNpc(actor); return true;
                    case "sethealth":
                        if (float.TryParse(parameter, NumberStyles.Float, CultureInfo.InvariantCulture, out float health) && float.IsFinite(health))
                            actor.Npc.SetHealth(health);
                        return true;
                    case "setrelationship":
                        AddRelationshipString(actor, parameter);
                        return true;
                    case "physdamagescale": case "setbodygroup":
                    case "ignoredangersounds": case "forgetentity":
                    case "forceinteractionwithnpc": case "perfectaccuracyon": case "perfectaccuracyoff":
                    case "allowdarknessspeech":
                    case "setanimlockedentity": case "clearanimlockedentity":
                        return true;
                    case "allowinteraction": case "disallowinteraction":
                        if (npc is Objects.AlyxVance hacker) hacker.InteractionAllowed = input == "allowinteraction";
                        return true;
                    case "giveemp":
                        if (npc is Objects.AlyxVance vance) vance.GiveEmp(parameter.Trim() is not ("" or "0") && !parameter.Trim().Equals("false", StringComparison.OrdinalIgnoreCase));
                        return true;
                    case "holsterweapon": case "holsteranddestroyweapon":
                        if (npc is Objects.CombineSoldier combineSoldier) combineSoldier.SetWeaponDrawn(false);
                        else if (npc is Objects.Metropolice officer) officer.SetWeaponDrawn(false);
                        return true;
                    case "unholsterweapon":
                        if (npc is Objects.CombineSoldier combineSoldier2) combineSoldier2.SetWeaponDrawn(true);
                        else if (npc is Objects.Metropolice officer2) officer2.SetWeaponDrawn(true);
                        return true;
                    case "becomeragdoll":
                        npc.CreateRagdoll(Vector3.zero);
                        RemoveActor(actor, activator);
                        return true;
                    case "break":
                        npc.ForceKill();
                        return true;
                }
            }
            return false;
        }

        private Actor SequenceSubject(Actor script, GameObject activator)
        {
            string selector = script.Entity.Keys.Get("m_iszEntity").Trim();
            if (selector.Length == 0) return null;
            if (selector.Equals("!activator", StringComparison.OrdinalIgnoreCase))
                return mapNpcs.Find(candidate => candidate.Npc && !candidate.Npc.IsDead &&
                    (candidate.Object == activator || candidate.Npc.gameObject == activator));
            if (selector.Equals("!player", StringComparison.OrdinalIgnoreCase)) return null;
            float radius = script.Entity.Keys.Number("m_flRadius") * SourceBsp.Units;
            Vector3 origin = script.Object.transform.position;
            bool Within(Actor candidate) => radius <= 0f ||
                (candidate.Npc.transform.position - origin).sqrMagnitude <= radius * radius;
            bool Free(Actor candidate) => !reservedNpcs.TryGetValue(candidate, out var owner) || owner.Script == script ||
                owner.Waiting || !owner.Begun;
            var named = mapNpcs.Where(candidate => candidate.Npc && !candidate.Npc.IsDead && !candidate.Removed &&
                Match(selector, candidate.Entity.Keys.Get("targetname")) && Within(candidate)).ToList();
            if (named.Count == 0)
                named = mapNpcs.Where(candidate => candidate.Npc && !candidate.Npc.IsDead && !candidate.Removed &&
                    Match(selector, candidate.Entity.Kind) && Within(candidate)).ToList();
            if (named.Count == 0) return null;
            if (script.Entity.HasFlag(1024) && script.Branches?.Count > 0)
            {
                var last = script.Branches[0];
                int at = named.IndexOf(last);
                if (at >= 0) named = named.Skip(at + 1).Concat(named.Take(at + 1)).ToList();
            }
            var pick = named.FirstOrDefault(Free) ?? named.FirstOrDefault();
            if (pick != null && script.Entity.HasFlag(1024)) script.Branches = new List<Actor> { pick };
            return pick;
        }

        private void BeginSequence(Actor script, GameObject activator, bool wait)
        {
            if (!script.Enabled || script.Removed) return;
            if (scripts.TryGetValue(script, out var state))
            {
                if (!wait)
                {
                    state.Waiting = false;
                    state.LoopAction = false;
                }
                return;
            }
            state = new Sequence { Script = script, Waiting = wait };
            scripts.Add(script, state);
            state.Routine = StartCoroutine(RunSequence(state, activator));
        }

        private IEnumerator RunSequence(Sequence state, GameObject activator)
        {
            var script = state.Script;
            var keys = script.Entity.Keys;
            Actor subject = null;
            while (!script.Removed && script.Object)
            {
                subject = SequenceSubject(script, activator);
                if (subject != null) break;
                if (ScriptedProp(script) is { } prop)
                {
                    yield return prop.Act(state, activator);
                    if (scripts.TryGetValue(script, out var stuck) && stuck == state) CancelScript(script, activator);
                    yield break;
                }
                if (!script.Entity.HasFlag(2048) && state.StartTime == 0 && !state.Ready)
                {
                    state.Ready = true;
                    Fire(script, "OnCancelSequence", activator);
                    Fire(script, "OnCancelFailedSequence", activator);
                }
                yield return new WaitForSeconds(1f);
            }
            state.Ready = false;
            if (subject == null) { scripts.Remove(script); yield break; }
            var npc = subject.Npc;
            bool Alive() => npc && (!npc.IsDead || script.Entity.HasFlag(4096) && state.Begun) && script.Object && !script.Removed &&
                scripts.TryGetValue(script, out var current) && current == state;
            while (Alive() && reservedNpcs.TryGetValue(subject, out var previous) && previous != state)
            {
                if (previous.Waiting || !previous.Begun) CancelScript(previous.Script, activator, false);
                else yield return null;
            }
            if (!Alive()) { CancelScript(script, activator); yield break; }
            var captured = Capture(subject, script);
            captured.Routine = state.Routine;
            captured.Waiting = state.Waiting;
            state = captured;
            scripts[script] = state;
            reservedNpcs[subject] = state;
            subject.WaitForScript = false;
            subject.Sleep = 0;
            RefreshNpc(subject);
            if (keys.Number("m_bDisableNPCCollisions") != 0) SetNpcCollisions(npc, false);

            var marker = script.Object.transform;
            float yaw = marker.eulerAngles.y;
            switch ((int)keys.Number("m_fMoveTo"))
            {
                case 4:
                    bool free = state.HasBody && !state.Body.ScriptHeld;
                    if (state.HasBody && state.Body.ScriptHold(marker.position)) state.Held = free;
                    else
                    {
                        if (state.Agent && state.Agent.isActiveAndEnabled && state.Agent.isOnNavMesh) state.Agent.Warp(marker.position);
                        npc.transform.position = marker.position;
                    }
                    if (state.HasBody) state.Body.ScriptSetYaw(yaw);
                    else npc.transform.rotation = Quaternion.Euler(0, yaw, 0);
                    break;
                case 1: case 2: case 3:
                    if (state.HasBody && state.Body.ScriptHeld) state.Body.ScriptHold(null);
                    var move = new MoveResult();
                    for (int tries = 1; ; tries++)
                    {
                        yield return MoveNpc(state, marker.position, (int)keys.Number("m_fMoveTo") == 2, .13f, 30f, move, Alive);
                        if (!Alive()) { CancelScript(script, activator); yield break; }
                        if (move.Reached) break;
                        // valve's schedule just fails and starts over. giving up here is how you get people standing around forever.
                        if (tries >= 5 && !PlayerSees(npc) && !PlayerSeesPoint(marker.position))
                        {
                            Log.Chatty($"[Source] {subject.Entity.Kind} '{subject.Entity.Keys.Get("targetname")}' can't walk to '{keys.Get("targetname")}', moving them while you're not looking.");
                            if (state.Agent && state.Agent.isActiveAndEnabled && state.Agent.isOnNavMesh) state.Agent.Warp(marker.position);
                            npc.transform.position = marker.position;
                            break;
                        }
                        Rest(state, null);
                        yield return new WaitForSeconds(1f);
                    }
                    yield return TurnNpc(state, yaw, Alive);
                    break;
                case 5:
                    yield return TurnNpc(state, yaw, Alive);
                    break;
            }
            if (!Alive()) { CancelScript(script, activator); yield break; }

            if (script.Entity.HasFlag(1))
                while (Alive() && !PlayerSees(npc)) yield return null;
            string preIdle = keys.Get("m_iszIdle");
            while (Alive() && state.Waiting)
            {
                Rest(state, preIdle);
                yield return null;
            }
            state.Ready = true;
            string name = keys.Get("targetname");
            if (name.Length > 0)
                while (Alive() && scripts.Values.Any(other => other != state && !other.Script.Removed &&
                    other.Script.Entity.Kind is "scripted_sequence" or "aiscripted_sequence" &&
                    other.Script.Entity.Keys.Get("targetname").Equals(name, StringComparison.OrdinalIgnoreCase) && !other.Ready))
                {
                    Rest(state, preIdle);
                    yield return null;
                }
            if (!Alive()) { CancelScript(script, activator); yield break; }

            state.Begun = true;
            state.StartTime = Time.time;
            Fire(script, "OnBeginSequence", npc.gameObject);
            yield return PlayAndWait(state, keys.Get("m_iszEntry"), Alive);
            if (!Alive()) { CancelScript(script, activator); yield break; }
            state.LoopAction = keys.Number("m_bLoopActionSequence") != 0;
            do yield return PlayAndWait(state, keys.Get("m_iszPlay"), Alive);
            while (Alive() && state.LoopAction);
            if (!Alive()) { CancelScript(script, activator); yield break; }

            var next = Find(keys.Get("m_iszNextScript"));
            Fire(script, "OnEndSequence", npc.gameObject);
            string postIdle = keys.Get("m_iszPostIdle");
            if (postIdle.Length > 0 && next == null)
            {
                yield return PlayAndWait(state, postIdle, Alive);
                if (script.Entity.HasFlag(256))
                {
                    state.Waiting = true;
                    while (Alive() && state.Waiting && reservedNpcs.TryGetValue(subject, out var owner) && owner == state)
                    {
                        StepRootMotion(state);
                        if (!SequencePlaying(state) || state.Studio && state.Studio.SequenceLooped) PlaySequenceClip(state, postIdle);
                        yield return null;
                    }
                }
            }
            if (!Alive()) { CancelScript(script, activator); yield break; }
            ReleaseSequence(state);
            if (!script.Entity.HasFlag(4)) script.Enabled = false;
            Fire(script, "OnPostIdleEndSequence", npc.gameObject);
            if (next != null && (next != script || script.Entity.HasFlag(4))) BeginSequence(next, npc.gameObject, false);
        }

        // no idle named means the regular ACT_IDLE, not whatever pose the last clip died in.
        private void Rest(Sequence state, string idle)
        {
            if (string.IsNullOrWhiteSpace(idle))
            {
                if (state.HasBody) state.Body.ScriptPlaying(false);
            }
            else if (!SequencePlaying(state) || state.Studio && state.Studio.SequenceLooped) PlaySequenceClip(state, idle);
        }

        private static bool PlayerSeesPoint(Vector3 point)
        {
            var camera = Camera.main;
            if (!camera) return false;
            Vector3 at = point + Vector3.up * (36f * SourceBsp.Units), screen = camera.WorldToViewportPoint(at);
            return screen.z > 0 && screen.x is >= 0f and <= 1f && screen.y is >= 0f and <= 1f &&
                !Physics.Linecast(camera.transform.position, at, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private bool PlayerSees(GNPC npc)
        {
            var camera = Camera.main;
            if (!camera || !npc) return false;
            Vector3 at = npc.WorldSpaceCenter();
            Vector3 screen = camera.WorldToViewportPoint(at);
            return screen.z > 0 && screen.x is >= 0f and <= 1f && screen.y is >= 0f and <= 1f &&
                (!Physics.Linecast(camera.transform.position, at, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.transform.IsChildOf(npc.transform));
        }

        private void SetNpcCollisions(GNPC npc, bool enabled)
        {
            var mine = npc.GetComponentsInChildren<Collider>(true).Where(collider => !collider.isTrigger).ToArray();
            foreach (var other in mapNpcs)
            {
                if (!other.Npc || other.Npc == npc) continue;
                foreach (var theirs in other.Npc.GetComponentsInChildren<Collider>(true))
                    if (!theirs.isTrigger)
                        foreach (var collider in mine) Physics.IgnoreCollision(collider, theirs, !enabled);
            }
        }

        private void CancelScript(Actor script, GameObject activator, bool fire = true)
        {
            if (!scripts.TryGetValue(script, out var state)) return;
            if (state.Routine != null) StopCoroutine(state.Routine);
            bool started = state.Begun;
            ReleaseSequence(state);
            if (!fire) return;
            Fire(script, "OnCancelSequence", activator);
            if (!started) Fire(script, "OnCancelFailedSequence", activator);
        }

        private void ReleaseSequence(Sequence state)
        {
            if (scripts.TryGetValue(state.Script, out var owner) && owner == state) scripts.Remove(state.Script);
            state.Prop?.Released();
            if (state.Subject == null || !reservedNpcs.TryGetValue(state.Subject, out var npcOwner) || npcOwner != state) return;
            reservedNpcs.Remove(state.Subject);
            Uncapture(state);
            if (state.Subject.Npc && state.Script.Entity.Keys.Number("m_bDisableNPCCollisions") != 0)
                SetNpcCollisions(state.Subject.Npc, true);
            RefreshNpc(state.Subject);
        }

        private void OnDestroy()
        {
            if (antlionMap == this) antlionMap = null;
            if (mapAnims != null && Studio.StudioAssets.MapAnims == mapAnims) Studio.StudioAssets.MapAnims = null;
            if (helicopterMap == this) helicopterMap = null;
            if (SourceDarknessSight.Visible?.Target == this) SourceDarknessSight.Visible = null;
            if (nodeLinkMap == this)
            {
                nodeLinkMap = null;
                SourceGroundRoute.SegmentAllowed = null;
            }
            DropAllLogic();
            DropCameras();
            if (SourceMapSpeech.Globals == globals)
            {
                SourceMapSpeech.Globals = null;
                SourceMapSpeech.Map = null;
            }
            ReleaseMicrophones();
            SourceGameHooks.MapDsp(this, null);
            foreach (var state in scripts.Values.ToArray()) ReleaseSequence(state);
            foreach (var scene in playingScenes.Values) ReleaseScene(scene);
            foreach (var goal in goals.Keys.ToArray()) StopGoal(goal, false);
            if (viewControl != null) DisableViewControl(viewControl);
        }
    }
}
