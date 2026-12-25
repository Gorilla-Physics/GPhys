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
using GPhys.Types;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int TintId = Shader.PropertyToID("_SourceTint");

        private bool GenericEntityInput(Actor actor, string input, string parameter, GameObject activator, Connection source)
        {
            switch (input)
            {
                case "kill":
                    RemoveActor(actor, activator);
                    return true;
                case "killhierarchy":
                    foreach (var child in actors.Where(other => other != actor && !other.Removed && other.Object &&
                        other.Object.transform.IsChildOf(actor.Object.transform)).ToArray())
                        RemoveActor(child, activator);
                    RemoveActor(actor, activator);
                    return true;
                case "addoutput":
                    AddOutput(actor, parameter);
                    return true;
                case "fireuser1": case "fireuser2": case "fireuser3": case "fireuser4":
                    Fire(actor, "OnUser" + input[8..], activator, parameter);
                    return true;
                case "setparentattachment":
                case "setparentattachmentmaintainoffset":
                    SetParentAttachment(actor, parameter, input.EndsWith("maintainoffset", StringComparison.Ordinal));
                    return true;
                case "setdamagefilter":
                    actor.DamageFilter = parameter.Length == 0 ? null : Find(parameter);
                    return true;
                case "alpha":
                    if (TryNumber(parameter, out float alpha)) SetAlpha(actor, Mathf.Clamp01(alpha / 255f));
                    return true;
                case "color":
                    SetColor(actor, parameter);
                    return true;
                case "setmodel":
                    if (parameter.Length > 0 && setPropModel != null)
                    {
                        setPropModel(actor.Entity, parameter.Trim());
                        if (actor.Npc) actor.Npc.SendMessage("OnModelChanged", SendMessageOptions.DontRequireReceiver);
                    }
                    return true;
                case "setmodelscale":
                    SetModelScale(actor, parameter);
                    return true;
                case "setbodygroup":
                    if (actor.Npc && int.TryParse(parameter, NumberStyles.Integer, CultureInfo.InvariantCulture, out int group) &&
                        group >= 0)
                        actor.Npc.ForceChangeState("bodygroup " + group.ToString(CultureInfo.InvariantCulture));
                    return true;
                case "ignite": case "ignitelifetime": case "ignitenumhitboxfires": case "ignitehitboxfirescale":
                    IgniteActor(actor);
                    return true;
                case "extinguish":
                    ExtinguishActor(actor);
                    return true;
                case "sethealth":
                    if (actor.Npc && TryNumber(parameter, out float npcHealth)) actor.Npc.SetHealth(npcHealth);
                    else if (TryNumber(parameter, out float health)) actor.SpawnHealth = Mathf.Max(0f, health);
                    return true;
                case "wake":
                    actor.Enabled = true;
                    if (actor.Npc) actor.Npc.disableThinking = false;
                    Fire(actor, "OnWake", activator);
                    return true;
                case "gagenable":
                    if (actor.Npc) actor.Npc.SpawnFlags |= (SpawnFlags)2UL;
                    return true;
                case "gagdisable":
                    if (actor.Npc) actor.Npc.SpawnFlags &= ~(SpawnFlags)2UL;
                    return true;
                case "setsquad":
                    if (actor.Npc)
                    {
                        actor.Npc.LeaveSquad();
                        actor.Entity.Keys["squadname"] = parameter;
                    }
                    return true;
                case "setshadow":
                    return false;
                case "enableshadow":
                case "disableshadow":
                    actor.ShadowsDisabled = input == "disableshadow";
                    var owner = MapActorTransform(actor);
                    if (owner)
                        foreach (var renderer in owner.GetComponentsInChildren<Renderer>(true))
                            if (renderer is MeshRenderer or SkinnedMeshRenderer)
                                renderer.shadowCastingMode = input == "enableshadow"
                                    ? UnityEngine.Rendering.ShadowCastingMode.On
                                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                    return true;
            }
            return false;
        }

        private void RemoveActor(Actor actor, GameObject activator)
        {
            if (actor == null || actor.Removed) return;
            StopMaterialMotion(actor);
            if (actor.Motion != null) { StopCoroutine(actor.Motion); actor.Motion = null; }
            CancelScript(actor, activator);
            StopScene(actor, activator, false);
            StopGoal(actor, false);
            StopGoals(actor);
            if (viewControl == actor) DisableViewControl(actor);
            actor.Removed = true;
            // whatever it already sent is in the mail. relays that fire once count on that.
            RemoveLogic(actor);
            NotifyBranchListeners(actor, activator);
            if (actor.Npc) Destroy(actor.Npc.gameObject);
            if (actor.Object) Destroy(actor.Object);
        }

        private void AddOutput(Actor actor, string text)
        {
            text = text.Trim();
            int split = text.IndexOfAny(new[] { ' ', '\t' });
            if (split <= 0 || split >= text.Length - 1) return;
            string output = text[..split].Trim();
            string rest = text[(split + 1)..].Trim();
            string[] parts = rest.Split(':');
            if (parts.Length < 2) return;
            string target = parts[0].Trim();
            string input = parts[1].Trim();
            string parameter = string.Empty;
            float delay = 0f;
            int times = -1;
            if (parts.Length >= 5)
            {
                parameter = string.Join(":", parts, 2, parts.Length - 4);
                float.TryParse(parts[^2], NumberStyles.Float, CultureInfo.InvariantCulture, out delay);
                if (!int.TryParse(parts[^1], out times)) times = -1;
            }
            else if (parts.Length == 3)
            {
                parameter = string.Join(":", parts, 2, 1);
                int.TryParse(parts[2], out times);
            }
            else if (parts.Length == 4)
            {
                float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out delay);
                int.TryParse(parts[3], out times);
            }
            if (string.IsNullOrWhiteSpace(output) || string.IsNullOrWhiteSpace(target)) return;
            actor.Outputs.Add(new Connection
            {
                Event = output,
                Target = target,
                Input = input,
                Parameter = parameter,
                Delay = float.IsFinite(delay) ? Mathf.Clamp(delay, 0f, 3600f) : 0f,
                Times = times
            });
        }

        private void SetParentAttachment(Actor actor, string name, bool maintainOffset)
        {
            Transform pose = actor.Npc ? actor.Npc.transform : actor.Object.transform;
            Transform parent = actor.Object ? actor.Object.transform.parent : pose.parent;
            if (!pose || !parent) return;
            Transform attachment = null;
            // real attachments first, some bones love to share their names.
            var host = ActorOf(parent.gameObject);
            var rig = host is { Npc: null } && host.Entity.Keys.Get("model").Length > 0 && visualGeometry != null
                ? visualGeometry.Rig(host.Object, host.Entity.Keys.Get("model"), (int)host.Entity.Keys.Number("skin")) : null;
            bool rigged = rig && (attachment = rig.Attachment(name));
            if (!attachment)
            foreach (var candidate in parent.GetComponentsInChildren<Transform>(true))
                if (candidate.name.Equals(name, StringComparison.OrdinalIgnoreCase)) { attachment = candidate; break; }
            if (!attachment) return;
            Vector3 position = pose.position;
            Quaternion rotation = pose.rotation;
            pose.SetParent(attachment, true);
            if (maintainOffset)
            {
                pose.position = position;
                pose.rotation = rotation;
            }
            else
            {
                pose.localPosition = Vector3.zero;
                // attachments look down their right side, point entities and npcs look forward.
                pose.localRotation = rigged && !SidewaysModel(actor) ? Quaternion.Euler(0, 90f, 0) : Quaternion.identity;
                actor.Home = Vector3.zero;
                actor.Rest = pose.localRotation;
                actor.Travel = Vector3.zero;
                actor.OpenRotation = Quaternion.identity;
            }
        }

        private static void SetAlpha(Actor actor, float alpha)
        {
            if (!actor.Object) return;
            foreach (var renderer in actor.Object.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.materials;
                foreach (var material in materials)
                {
                    if (!material) continue;
                    if (material.HasProperty(OpacityId)) material.SetFloat(OpacityId, alpha);
                    if (material.HasProperty("_Color")) material.color = new Color(material.color.r, material.color.g, material.color.b, alpha);
                }
            }
        }

        private static void SetColor(Actor actor, string parameter)
        {
            var parts = parameter.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 || !actor.Object) return;
            float r = 1f, g = 1f, b = 1f, a = -1f;
            float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out r);
            float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out g);
            float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out b);
            if (parts.Length >= 4) float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out a);
            Vector4 tint = new Vector4(r / 255f, g / 255f, b / 255f, 1f);
            foreach (var renderer in actor.Object.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.materials;
                foreach (var material in materials)
                {
                    if (!material) continue;
                    if (material.HasProperty(TintId)) material.SetVector(TintId, tint);
                    if (material.HasProperty("_Color"))
                    {
                        float alpha = a >= 0f ? Mathf.Clamp01(a / 255f) : material.color.a;
                        material.color = new Color(tint.x, tint.y, tint.z, alpha);
                    }
                }
            }
        }

        private void SetModelScale(Actor actor, string parameter)
        {
            if (!actor.Object) return;
            var parts = parameter.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0 || !TryNumber(parts[0], out float scale)) return;
            scale = Mathf.Clamp(scale, .01f, 100f);
            actor.Object.transform.localScale = actor.BaseScale * scale;
        }

        private void IgniteActor(Actor actor)
        {
            if (actor.Ignited) return;
            actor.Ignited = true;
            GameObject target = actor.Npc ? actor.Npc.gameObject : actor.Object;
            if (target) FlameManager.IgniteEntity(target, false);
        }

        private void ExtinguishActor(Actor actor)
        {
            actor.Ignited = false;
            GameObject target = actor.Npc ? actor.Npc.gameObject : actor.Object;
            if (target) FlameManager.ExtinguishEntity(target);
        }
    }
}
