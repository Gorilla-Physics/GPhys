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

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        internal sealed class AutoSaveFx
        {
            internal int Count, DangerousCount, SafeCount, MinHitPoints, MinHitPointsToCommit;
            internal bool ActiveAutosave, DangerousPending;
            internal float DangerousUntil, StartTime = -1f, NextThink;
            internal float TriggerHitPoints, TimeToTrigger, DangerousTime;
        }

        private readonly List<Actor> autoSaves = new();

        // server/logicentities.cpp:2380-2455, 2457-2555 and server/triggers.cpp:2571-2658.
        // HL2: these entities ask the engine to write a save game. GPhys has no save state, so requests,
        // health thresholds and dangerous-save timers are tracked honestly and nothing is written to disk.
        private void BindAutoSave(Actor actor)
        {
            var keys = actor.Entity.Keys;
            actor.AutoSave = new AutoSaveFx
            {
                MinHitPoints = (int)keys.Number("MinimumHitPoints"),
                MinHitPointsToCommit = (int)keys.Number("MinHitPointsToCommit"),
                TriggerHitPoints = keys.Number("TriggerHitPoints"),
                TimeToTrigger = keys.Number("TimeToTrigger"),
                DangerousTime = keys.Number("DangerousTime")
            };
            autoSaves.Add(actor);
        }

        // server/logic_achievement.cpp:136-181: OnFired fires only with a name and while enabled.
        private bool AutoSaveInput(Actor actor, string input, string parameter, GameObject activator)
        {
            string kind = actor.Entity.Kind;
            if (kind == "logic_achievement")
            {
                switch (input)
                {
                    case "fireevent":
                        string id = actor.Entity.Keys.Get("achievementevent");
                        if (!actor.Enabled || id.Length == 0) return true;
                        actor.Value++;
                        Log.Info($"achievement event {id} fired (GPhys has no platform achievement api)");
                        Fire(actor, "OnFired", activator, "", actor.Object);
                        return true;
                    case "enable": actor.Enabled = true; return true;
                    case "disable": actor.Enabled = false; return true;
                    case "toggle": actor.Enabled = !actor.Enabled; return true;
                    default: return false;
                }
            }
            var save = actor.AutoSave;
            if (save == null) return false;
            switch (input)
            {
                case "save":
                    if (kind == "trigger_autosave") return false;
                    AutoSaveRequest(actor, false, 0f);
                    return true;
                case "savedangerous":
                    if (kind == "trigger_autosave") return false;
                    if (!TryNumber(parameter, out float duration)) duration = 0f;
                    AutoSaveRequest(actor, true, duration);
                    return true;
                case "setminhitpointsthreshold":
                    if (kind == "trigger_autosave") return false;
                    if (TryNumber(parameter, out float threshold)) save.MinHitPoints = Mathf.Clamp((int)threshold, 0, 100);
                    return true;
                case "enable":
                    if (kind != "logic_active_autosave") return false;
                    actor.Enabled = true;
                    save.ActiveAutosave = true;
                    save.StartTime = -1f;
                    save.NextThink = Time.time;
                    return true;
                case "disable":
                    if (kind != "logic_active_autosave") return false;
                    actor.Enabled = false;
                    save.ActiveAutosave = false;
                    return true;
                default:
                    return false;
            }
        }

        private static float PlayerHealth() => GTHealth.Instance ? GTHealth.Instance.currentHealth : 100f;

        // server/logicentities.cpp:2411-2455 CLogicAutosave::InputSave and InputSaveDangerous
        private void AutoSaveRequest(Actor actor, bool dangerous, float duration)
        {
            var save = actor.AutoSave;
            if (dangerous)
            {
                if (save.DangerousPending && Time.time <= save.DangerousUntil) save.SafeCount++;
                if (PlayerHealth() < save.MinHitPoints) return;
                save.Count++;
                save.DangerousCount++;
                save.DangerousPending = true;
                save.DangerousUntil = Time.time + duration;
                Log.Chatty($"{actor.Entity.Kind} asked for a dangerous autosave, but gphys keeps no save state");
                return;
            }
            save.Count++;
            Log.Chatty($"{actor.Entity.Kind} asked for an autosave, but gphys keeps no save state");
        }

        // server/triggers.cpp:2615-2658 CTriggerSave::Touch removes the trigger and asks for a save.
        private void TouchAutoSave(Actor actor, GameObject activator)
        {
            var save = actor.AutoSave;
            if (save == null) return;
            float dangerous = actor.Entity.Keys.Number("DangerousTimer");
            int minimum = (int)actor.Entity.Keys.Number("MinimumHitPoints");
            float health = PlayerHealth();
            if (dangerous != 0f && save.DangerousPending && Time.time <= save.DangerousUntil) save.SafeCount++;
            RemoveActor(actor, activator);
            if (dangerous == 0f) AutoSaveRequest(actor, false, 0f);
            else if (health >= minimum)
            {
                save.DangerousPending = true;
                AutoSaveRequest(actor, true, dangerous);
            }
        }

        // server/logicentities.cpp:2457-2555 CLogicActiveAutosave::SaveThink
        internal void UpdateAutoSaves()
        {
            float now = Time.time;
            foreach (var actor in autoSaves)
            {
                var save = actor.AutoSave;
                if (save == null || actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                if (save.DangerousPending && now > save.DangerousUntil) save.DangerousPending = false;
                if (!save.ActiveAutosave || !actor.Enabled || now < save.NextThink) continue;
                float health = PlayerHealth();
                if (save.StartTime < 0f)
                {
                    if (health <= save.MinHitPoints) save.StartTime = now;
                }
                else if (health >= save.TriggerHitPoints)
                {
                    if (save.DangerousTime == 0f) AutoSaveRequest(actor, false, 0f);
                    else AutoSaveRequest(actor, true, save.DangerousTime);
                    save.StartTime = -1f;
                }
                else if (save.TimeToTrigger > 0f && now - save.StartTime > save.TimeToTrigger)
                    save.StartTime = -1f;
                save.NextThink = now + (save.StartTime < 0f ? 1f : .5f);
            }
        }
    }
}
