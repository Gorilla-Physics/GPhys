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
        private const uint SpeakerStartSilent = 1, SpeakerEverywhere = 2;

        internal sealed class ControlFx
        {
            internal string Kind = "", Text = "", File = "", Attach1 = "", Attach2 = "";
            internal float WaterStart = 1000f, WaterEnd = 2000f;
            internal float Fov = 75f, ZoomRate = .05f, TargetFov;
            internal bool Zoomed;
            internal float MinFalloff, MaxFalloff, MaxWeight = 1f, FadeIn, FadeOut, CurWeight, StartWeight, FadeStart, Weight;
            internal bool Enabled = true, FadeOutActive;
            internal int Count;
            internal float HoldUntil = -1f;
            internal float DelayMin = 5f, DelayMax = 15f, NextThink = -1f;
            internal bool CollisionsEnabled;
            internal int Pairs = -1;
            internal float Retry;
            internal bool SunUseAngles, SunResolved;
            internal float SunPitch, SunYaw, SunSize = 16f, SunOverlaySize = 16f, SunHdr = 1f;
            internal Vector3 SunDirection = Vector3.up;
            internal string SunTarget = "", SunMaterial = "", SunOverlayMaterial = "";
            internal Color SunColor = Color.white, SunOverlayColor = Color.white;
            internal int PortalNumber = -1;
            internal bool Open = true;
            internal float PortalFadeStart, PortalFadeDist, TranslucencyLimit, Fade = 1f;
            internal string Background = "";
        }

        private readonly List<Actor> controlActors = new();

        // server/WaterLODControl.cpp:60-70, server/env_zoom.cpp:47-51, server/colorcorrection.cpp:72-87,
        // server/EnvHudHint.cpp:44-50, server/maprules.cpp:293-313, server/hl2/env_speaker.cpp:31-44,
        // server/logicentities.cpp:2617-2631.
        private void BindControl(Actor actor)
        {
            var keys = actor.Entity.Keys;
            string kind = actor.Entity.Kind;
            var control = new ControlFx { Kind = kind };
            switch (kind)
            {
                case "water_lod_control":
                    control.WaterStart = keys.Number("cheapwaterstartdistance", 1000f);
                    control.WaterEnd = keys.Number("cheapwaterenddistance", 2000f);
                    break;
                case "env_zoom":
                    control.Fov = keys.Number("FOV", 75f);
                    control.ZoomRate = keys.Number("Rate", .05f);
                    break;
                case "color_correction":
                    control.MinFalloff = keys.Number("minfalloff");
                    control.MaxFalloff = keys.Number("maxfalloff");
                    control.MaxWeight = keys.Number("maxweight", 1f);
                    control.FadeIn = keys.Number("fadeInDuration");
                    control.FadeOut = keys.Number("fadeOutDuration");
                    control.File = keys.Get("filename");
                    // colorcorrection.cpp:157-170: StartDisabled clears the weight, otherwise it starts at full weight.
                    control.Enabled = keys.Number("StartDisabled") == 0f;
                    control.CurWeight = control.Enabled ? 1f : 0f;
                    control.StartWeight = control.CurWeight;
                    break;
                case "env_hudhint":
                case "game_text":
                    control.Text = keys.Get("message");
                    control.Enabled = false;
                    break;
                case "env_speaker":
                    control.File = keys.Get("rulescript");
                    if (control.File.Length == 0)
                    {
                        // env_speaker.cpp:57-67: a speaker without a rule script removes itself.
                        actor.Removed = true;
                        return;
                    }
                    control.DelayMin = keys.Number("delaymin", 5f);
                    control.DelayMax = Mathf.Max(control.DelayMin, keys.Number("delaymax", 15f));
                    // env_speaker.cpp:82-90: StartSilent holds the first announcement until an input.
                    if ((actor.Entity.SpawnFlags & SpeakerStartSilent) == 0)
                        control.NextThink = Time.time + Random.Range(5f, 15f);
                    break;
                case "logic_collision_pair":
                    control.Attach1 = keys.Get("attach1");
                    control.Attach2 = keys.Get("attach2");
                    control.CollisionsEnabled = keys.Number("startdisabled") == 0f;
                    break;
                case "env_sun":
                    // server/sun.cpp:77-194 CSun keys, default materials and direction
                    control.SunUseAngles = keys.Number("use_angles") != 0f;
                    control.SunPitch = keys.Number("pitch");
                    control.SunYaw = keys.Number("angle");
                    control.SunSize = keys.Number("size", 16f);
                    control.SunOverlaySize = keys.Get("overlaysize").Length > 0 ? keys.Number("overlaysize") : control.SunSize;
                    if (Mathf.Abs(control.SunOverlaySize + 1f) < .001f) control.SunOverlaySize = control.SunSize;
                    control.SunTarget = keys.Get("target");
                    control.SunColor = TryColor(keys.Get("rendercolor"), out var sunColor) ? sunColor : Color.white;
                    control.SunOverlayColor = TryColor(keys.Get("overlaycolor"), out var overlay) ? overlay : Color.white;
                    control.SunMaterial = SunMaterial(keys.Get("material"));
                    control.SunOverlayMaterial = SunMaterial(keys.Get("overlaymaterial"));
                    control.SunHdr = keys.Number("HDRColorScale", 1f);
                    ResolveSunDirection(actor, control);
                    break;
                case "func_areaportal":
                    // server/func_areaportal.cpp:38-57,138-151
                    control.PortalNumber = (int)keys.Number("portalnumber", -1f);
                    control.Open = keys.Get("StartOpen").Length == 0 || keys.Number("StartOpen") != 0f;
                    break;
                case "func_areaportalwindow":
                    // server/func_areaportalwindow.cpp:34-42,60-64,116-128
                    control.PortalNumber = (int)keys.Number("portalnumber", -1f);
                    control.PortalFadeStart = keys.Number("FadeStartDist");
                    control.PortalFadeDist = keys.Number("FadeDist", keys.Number("FadeEndDist"));
                    control.TranslucencyLimit = keys.Number("TranslucencyLimit");
                    control.Background = keys.Get("BackgroundBModel");
                    control.Open = true;
                    break;
                case "func_occluder":
                    // server/func_occluder.cpp:36-68,91-111
                    control.PortalNumber = (int)keys.Number("occludernumber", -1f);
                    control.Open = keys.Number("StartActive", 1f) != 0f;
                    break;
            }
            actor.Control = control;
            controlActors.Add(actor);
            if (kind == "logic_collision_pair") ApplyCollisionPair(actor, control.CollisionsEnabled);
        }

        private bool ControlInput(Actor actor, string input, string parameter, GameObject activator)
        {
            var control = actor.Control;
            if (control == null) return false;
            switch (control.Kind)
            {
                case "water_lod_control":
                    // WaterLODControl.cpp:100-117: the water shader switches to a cheap material between the two distances.
                    if (input == "setcheapwaterstartdistance")
                    {
                        if (TryNumber(parameter, out float start)) control.WaterStart = start;
                        return true;
                    }
                    if (input == "setcheapwaterenddistance")
                    {
                        if (TryNumber(parameter, out float end)) control.WaterEnd = end;
                        return true;
                    }
                    return false;
                case "env_zoom":
                    // env_zoom.cpp:73-110: Zoom takes the player fov, UnZoom gives it back.
                    if (input == "zoom")
                    {
                        control.Zoomed = true;
                        control.TargetFov = control.Fov;
                        SetPlayerFov(actor, control.Fov, control.ZoomRate);
                        return true;
                    }
                    if (input == "unzoom")
                    {
                        control.Zoomed = false;
                        control.TargetFov = 0f;
                        if (fovOwner == null || fovOwner == actor) SetPlayerFov(actor, 0f, 0f);
                        return true;
                    }
                    return false;
                case "color_correction":
                    switch (input)
                    {
                        case "enable": ColorCorrectionSet(control, true); return true;
                        case "disable": ColorCorrectionSet(control, false); return true;
                        case "setfadeinduration": if (TryNumber(parameter, out float fadeIn)) control.FadeIn = fadeIn; return true;
                        case "setfadeoutduration": if (TryNumber(parameter, out float fadeOut)) control.FadeOut = fadeOut; return true;
                        default: return false;
                    }
                case "env_hudhint":
                    if (input == "showhudhint")
                    {
                        control.Text = actor.Entity.Keys.Get("message");
                        control.Enabled = true;
                        control.Count++;
                        if (control.Text.Length > 0) Log.Chatty($"hud hint: {control.Text}");
                        return true;
                    }
                    if (input == "hidehudhint")
                    {
                        control.Enabled = false;
                        control.Count++;
                        return true;
                    }
                    return false;
                case "game_text":
                    if (input != "display") return false;
                    // maprules.cpp:342-378: singleplayer shows the message to the local player.
                    control.Text = actor.Entity.Keys.Get("message");
                    control.Enabled = true;
                    control.Count++;
                    var keys = actor.Entity.Keys;
                    control.HoldUntil = Time.time + Mathf.Max(0f, keys.Number("fadein") + keys.Number("holdtime") + keys.Number("fadeout"));
                    if (control.Text.Length > 0) Log.Chatty($"game text: {control.Text}");
                    return true;
                case "env_speaker":
                    switch (input)
                    {
                        case "turnon": control.NextThink = Time.time + .1f; return true;
                        case "turnoff": control.NextThink = -1f; return true;
                        case "toggle": control.NextThink = control.NextThink > 0f ? -1f : Time.time + .1f; return true;
                        default: return false;
                    }
                case "logic_collision_pair":
                    switch (input)
                    {
                        case "disablecollisions":
                            if (control.Pairs > 0 && !control.CollisionsEnabled) return true;
                            ApplyCollisionPair(actor, false);
                            return true;
                        case "enablecollisions":
                            if (control.Pairs > 0 && control.CollisionsEnabled) return true;
                            ApplyCollisionPair(actor, true);
                            return true;
                        default: return false;
                    }
                case "env_sun":
                    switch (input)
                    {
                        case "turnon": control.Enabled = true; return true;
                        case "turnoff": control.Enabled = false; return true;
                        case "setcolor":
                            if (TryColor(parameter, out var color)) control.SunColor = color;
                            return true;
                        default: return false;
                    }
                case "func_areaportal":
                    // func_areaportal.cpp:79-105: TurnOn closes the portal and TurnOff opens it.
                    switch (input)
                    {
                        case "open": control.Open = true; return true;
                        case "close": control.Open = false; return true;
                        case "toggle": control.Open = !control.Open; return true;
                        case "turnon": control.Open = false; return true;
                        case "turnoff": control.Open = true; return true;
                        default: return false;
                    }
                case "func_occluder":
                    switch (input)
                    {
                        case "activate": control.Open = true; return true;
                        case "deactivate": control.Open = false; return true;
                        case "toggle": control.Open = !control.Open; return true;
                        default: return false;
                    }
                case "func_areaportalwindow":
                    if (input == "setfadestartdistance")
                    {
                        if (TryNumber(parameter, out float startFade)) control.PortalFadeStart = startFade;
                        return true;
                    }
                    if (input == "setfadeenddistance")
                    {
                        if (TryNumber(parameter, out float endFade)) control.PortalFadeDist = endFade;
                        return true;
                    }
                    return false;
                default:
                    return false;
            }
        }

        private static string SunMaterial(string name)
        {
            if (name.Length == 0) return "sprites/light_glow02_add_noz";
            return name.EndsWith(".vmt", System.StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 4) : name;
        }

        private static bool TryColor(string parameter, out Color color)
        {
            color = Color.white;
            var parts = parameter.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) return false;
            if (!TryNumber(parts[0], out float red) || !TryNumber(parts[1], out float green) ||
                !TryNumber(parts[2], out float blue)) return false;
            color = new Color(Mathf.Clamp01(red / 255f), Mathf.Clamp01(green / 255f), Mathf.Clamp01(blue / 255f), 1f);
            return true;
        }

        // server/sun.cpp:118-133: use_angles builds the direction from pitch and angle, otherwise origin minus target.
        private void ResolveSunDirection(Actor actor, ControlFx control)
        {
            if (control.SunUseAngles)
            {
                control.SunDirection = (Quaternion.Euler(-control.SunPitch, control.SunYaw, 0f) * Vector3.forward).normalized;
                control.SunResolved = true;
            }
            if (control.SunTarget.Length > 0)
            {
                var target = Find(control.SunTarget);
                if (target?.Object)
                {
                    control.SunDirection = (actor.Object.transform.position - target.Object.transform.position).normalized;
                    control.SunResolved = true;
                }
            }
            if (!control.SunResolved) control.SunDirection = Vector3.up;
        }

        // colorcorrection.cpp:259-307 InputEnable and InputDisable
        private static void ColorCorrectionSet(ControlFx control, bool enable)
        {
            control.Enabled = enable;
            control.FadeStart = Time.time;
            control.StartWeight = control.CurWeight;
            control.FadeOutActive = !enable;
            if (enable)
            {
                if (control.FadeIn <= 0f) control.CurWeight = control.MaxWeight;
            }
            else if (control.FadeOut <= 0f) control.CurWeight = 0f;
        }

        // logicentities.cpp:2564-2587 CLogicCollisionPair::EnableCollisions
        private void ApplyCollisionPair(Actor actor, bool enable)
        {
            var control = actor.Control;
            var first = Find(control.Attach1);
            if (first?.Object == null)
            {
                control.Pairs = -1;
                control.Retry = Time.time + .25f;
                return;
            }
            // logicentities.cpp:2642-2656: an empty attach2 means the world, so there is no pair to toggle.
            if (control.Attach2.Length == 0)
            {
                control.Pairs = 0;
                control.CollisionsEnabled = enable;
                return;
            }
            var second = Find(control.Attach2);
            if (second?.Object == null || first == second)
            {
                control.Pairs = -1;
                control.Retry = Time.time + .25f;
                return;
            }
            var a = first.Object.GetComponentsInChildren<Collider>(true);
            var b = second.Object.GetComponentsInChildren<Collider>(true);
            int pairs = 0;
            foreach (var one in a)
                foreach (var two in b)
                {
                    Physics.IgnoreCollision(one, two, !enable);
                    pairs++;
                }
            control.Pairs = pairs;
            control.CollisionsEnabled = enable;
        }

        // env_speaker.cpp:256-296 CSpeaker::SpeakerThink and the talk semaphore wait
        private void SpeakerThink(Actor actor, ControlFx control)
        {
            control.Count++;
            var clip = loadSound?.Invoke(actor.Entity.Keys.Get("concept"));
            if (clip)
            {
                if (!actor.Sound)
                {
                    actor.Sound = actor.Object.AddComponent<AudioSource>();
                    actor.Sound.spatialBlend = (actor.Entity.SpawnFlags & SpeakerEverywhere) != 0 ? 0f : 1f;
                    actor.Sound.maxDistance = 80f;
                    actor.Sound.playOnAwake = false;
                }
                actor.Sound.PlayOneShot(clip);
            }
            control.NextThink = Time.time + Random.Range(control.DelayMin, control.DelayMax);
        }

        internal void UpdateControls()
        {
            float now = Time.time;
            float dt = Time.deltaTime;
            var view = SoundListener;
            foreach (var actor in controlActors)
            {
                var control = actor.Control;
                if (control == null || actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                switch (control.Kind)
                {
                    case "color_correction":
                        // colorcorrection.cpp:207-257 FadeInThink and FadeOutThink
                        if (control.Enabled)
                        {
                            if (control.CurWeight < control.MaxWeight && control.MaxWeight > 0f)
                            {
                                if (control.FadeIn <= 0f) control.CurWeight = control.MaxWeight;
                                else
                                {
                                    float time = control.FadeIn * Mathf.Max(.001f, 1f - Mathf.Clamp01(control.StartWeight / control.MaxWeight));
                                    control.CurWeight = Mathf.Lerp(control.StartWeight, control.MaxWeight,
                                        Mathf.Clamp01((now - control.FadeStart) / Mathf.Max(.001f, time)));
                                }
                            }
                        }
                        else if (control.CurWeight > 0f)
                        {
                            if (control.FadeOut <= 0f) control.CurWeight = 0f;
                            else
                            {
                                float time = control.FadeOut * Mathf.Clamp01(control.StartWeight / Mathf.Max(.001f, control.MaxWeight));
                                control.CurWeight = Mathf.Lerp(control.StartWeight, 0f,
                                    Mathf.Clamp01((now - control.FadeStart) / Mathf.Max(.001f, time)));
                            }
                        }
                        if (view)
                        {
                            float dist = Vector3.Distance(view.position, actor.Object.transform.position) / SourceBsp.Units;
                            float falloff = control.MaxFalloff > control.MinFalloff
                                ? Mathf.Clamp01((control.MaxFalloff - dist) / (control.MaxFalloff - control.MinFalloff)) : 1f;
                            control.Weight = control.CurWeight * falloff;
                        }
                        else control.Weight = control.CurWeight;
                        break;
                    case "game_text":
                        if (control.Enabled && control.HoldUntil >= 0f && now >= control.HoldUntil)
                        {
                            control.Enabled = false;
                            control.HoldUntil = -1f;
                        }
                        break;
                    case "env_speaker":
                        if (control.NextThink >= 0f && now >= control.NextThink) SpeakerThink(actor, control);
                        break;
                    case "logic_collision_pair":
                        if (control.Pairs < 0 && now >= control.Retry) ApplyCollisionPair(actor, control.CollisionsEnabled);
                        break;
                    case "env_sun":
                        if (!control.SunResolved && now >= control.Retry)
                        {
                            control.Retry = now + .5f;
                            ResolveSunDirection(actor, control);
                        }
                        break;
                    case "func_areaportalwindow":
                        if (view) UpdatePortalWindow(actor, view.position);
                        break;
                }
            }
        }

        // func_areaportalwindow.cpp:139-160 client fade: opaque near, TranslucencyLimit far.
        internal void UpdatePortalWindow(Actor actor, Vector3 viewPosition)
        {
            var control = actor.Control;
            var renderer = actor.Object ? actor.Object.GetComponentInChildren<Renderer>() : null;
            if (control == null || !renderer) return;
            var bounds = renderer.bounds;
            float dist = Vector3.Distance(viewPosition, bounds.ClosestPoint(viewPosition)) / SourceBsp.Units;
            float t = control.PortalFadeDist > control.PortalFadeStart
                ? Mathf.Clamp01((dist - control.PortalFadeStart) / (control.PortalFadeDist - control.PortalFadeStart)) : 1f;
            control.Fade = Mathf.Lerp(1f, Mathf.Clamp01(control.TranslucencyLimit), t);
            var material = renderer.sharedMaterial;
            if (material && material.HasProperty("_Opacity")) material.SetFloat("_Opacity", control.Fade);
        }
    }
}
