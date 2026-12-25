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
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private void StartRelay(Actor actor)
        {
            if (!actor.TemplateOnly && !actor.Removed && actor.Entity.Kind == "logic_relay" &&
                actor.Outputs.Any(output => output.Event.Equals("OnSpawn", StringComparison.OrdinalIgnoreCase) && output.Times != 0))
                StartCoroutine(FireOnSpawn(actor));
        }

        private IEnumerator FireOnSpawn(Actor actor)
        {
            yield return null;
            if (actor.Removed || !actor.Object) yield break;
            Fire(actor, "OnSpawn", actor.Object);
            if (actor.Entity.HasFlag(1)) Input(actor, "Kill", "", actor.Object);
        }

        private bool RelayInput(Actor actor, string input, GameObject activator)
        {
            switch (input)
            {
                case "toggle": actor.Enabled = !actor.Enabled; return true;
                case "cancelpending":
                    actor.OutputGeneration++;
                    actor.RelayReadyAt = 0f;
                    return true;
                case "enablerefire":
                    actor.RelayReadyAt = 0f;
                    return true;
                case "trigger":
                    if (!actor.Enabled || Time.time < actor.RelayReadyAt) return true;
                    if (!actor.Entity.HasFlag(2))
                    {
                        float longest = 0f;
                        foreach (var output in actor.Outputs)
                            if (output.Event.Equals("OnTrigger", StringComparison.OrdinalIgnoreCase) && output.Times != 0)
                                longest = Mathf.Max(longest, output.Delay);
                        actor.RelayReadyAt = Time.time + longest + .001f;
                    }
                    Fire(actor, "OnTrigger", activator);
                    if (actor.Entity.HasFlag(1)) Input(actor, "Kill", "", activator);
                    return true;
                default: return false;
            }
        }

        private bool MultiCompareInput(Actor actor, string input, string parameter, GameObject activator, Connection source)
        {
            if (input == "inputvalue")
            {
                if (!int.TryParse(parameter, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)) return true;
                (actor.CompareInputs ??= new Dictionary<object, int>())[(object)source ?? actor] = value;
                if (actor.PendingComparison == null) actor.PendingComparison = StartCoroutine(CompareNextFrame(actor, activator));
                return true;
            }
            if (input != "comparevalues") return false;
            if (actor.PendingComparison != null) StopCoroutine(actor.PendingComparison);
            actor.PendingComparison = null;
            CompareInputs(actor, activator);
            return true;
        }

        private IEnumerator CompareNextFrame(Actor actor, GameObject activator)
        {
            yield return null;
            actor.PendingComparison = null;
            if (!actor.Removed) CompareInputs(actor, activator);
        }

        private void CompareInputs(Actor actor, GameObject activator)
        {
            var keys = actor.Entity.Keys;
            var values = actor.CompareInputs?.Values;
            int expected = keys.Number("ShouldCompareToValue") != 0f ? (int)keys.Number("IntegerValue") : values?.FirstOrDefault() ?? 0;
            Fire(actor, values == null || values.All(value => value == expected) ? "OnEqual" : "OnNotEqual", activator);
        }

        private bool LogicInput(Actor actor, string input, float value, GameObject activator)
        {
            string kind = actor.Entity.Kind;
            var keys = actor.Entity.Keys;
            if (kind == "logic_branch_listener" && input == "test")
            {
                EvaluateBranches(actor, activator, true);
                return true;
            }
            if (input != "invalue" || kind is not ("math_remap" or "math_colorblend")) return false;
            bool color = kind == "math_colorblend";
            float low = keys.Number(color ? "inmin" : "in1");
            float high = keys.Number(color ? "inmax" : "in2", 1f);
            float bounded = Mathf.Clamp(value, Mathf.Min(low, high), Mathf.Max(low, high));
            if (bounded != value && actor.Entity.HasFlag(1)) return true;
            float fraction = low == high ? 0f : ((color ? bounded : value) - low) / (high - low);
            if (color)
            {
                var from = ReadColor(keys.Get("colormin"));
                var to = ReadColor(keys.Get("colormax"));
                Vector4 result = Vector4.LerpUnclamped(from, to, fraction);
                Fire(actor, "OutColor", activator, FormattableString.Invariant(
                    $"{Channel(result.x)} {Channel(result.y)} {Channel(result.z)} {Channel(result.w)}"));
            }
            else
            {
                float output = Mathf.LerpUnclamped(keys.Number("out1"), keys.Number("out2", 1f),
                    actor.Entity.HasFlag(2) ? Mathf.Clamp01(fraction) : fraction);
                if (float.IsFinite(output)) Fire(actor, "OutValue", activator, output.ToString(CultureInfo.InvariantCulture));
            }
            return true;
        }

        internal void BindBranchListeners(IEnumerable<Actor> group)
        {
            foreach (var listener in group)
            {
                if (listener.TemplateOnly || listener.Entity.Kind != "logic_branch_listener") continue;
                for (int i = 1; i <= 16; i++)
                {
                    string name = listener.Entity.Keys.Get("Branch" + i.ToString("00", CultureInfo.InvariantCulture));
                    if (name.Length == 0) continue;
                    foreach (var branch in actors)
                    {
                        if (branch.TemplateOnly || branch.Removed || branch.Entity.Kind != "logic_branch" ||
                            !Match(name, branch.Entity.Keys.Get("targetname"))) continue;
                        listener.Branches ??= new List<Actor>();
                        if (listener.Branches.Contains(branch)) continue;
                        listener.Branches.Add(branch);
                        (branch.BranchListeners ??= new List<Actor>()).Add(listener);
                    }
                }
            }
        }

        private void SetBranch(Actor branch, float value, GameObject activator)
        {
            if (branch.Value == value) return;
            branch.Value = value;
            NotifyBranchListeners(branch, activator);
        }

        private void NotifyBranchListeners(Actor branch, GameObject activator)
        {
            if (branch.BranchListeners == null) return;
            foreach (var listener in branch.BranchListeners.ToArray())
                EvaluateBranches(listener, activator, false);
        }

        private void EvaluateBranches(Actor listener, GameObject activator, bool force)
        {
            if (!listener.Enabled || listener.Removed || listener.TemplateOnly || !listener.Object) return;
            bool anyTrue = false, anyFalse = false;
            if (listener.Branches != null)
                foreach (var branch in listener.Branches)
                {
                    if (branch.Removed) continue;
                    if (branch.Value != 0f) anyTrue = true;
                    else anyFalse = true;
                }
            string result = anyTrue == anyFalse ? "OnMixed" : anyTrue ? "OnAllTrue" : "OnAllFalse";
            if (!force && listener.BranchResult == result) return;
            listener.BranchResult = result;
            Fire(listener, result, activator);
        }

        private static Vector4 ReadColor(string value)
        {
            var components = value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            var color = new Vector4(0f, 0f, 0f, 255f);
            for (int channel = 0; channel < Mathf.Min(4, components.Length); channel++)
                if (TryNumber(components[channel], out float parsed)) color[channel] = parsed;
            return color;
        }

        private static int Channel(float value) => (int)Mathf.Clamp(value, 0f, 255f);
    }
}
