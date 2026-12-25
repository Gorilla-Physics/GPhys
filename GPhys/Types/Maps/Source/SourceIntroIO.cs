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
using System.Globalization;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        internal const float DefaultFov = 75f;
        private float fovStart = DefaultFov, fovGoal = DefaultFov, fovTime, fovRate;
        private Actor fovOwner;
        internal Intro ActiveIntro { get; private set; }

        // CBasePlayer::GetFOV. nobody can zoom your actual eyes, so only the intro screen listens to this.
        internal float PlayerFov => Mathf.Lerp(fovStart, fovGoal, fovRate <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, (Time.time - fovTime) / fovRate));

        private void SetPlayerFov(Actor owner, float fov, float rate)
        {
            fovStart = PlayerFov;
            fovGoal = fov <= 0f ? DefaultFov : Mathf.Clamp(fov, 1f, 179f);
            fovTime = Time.time;
            fovRate = rate;
            fovOwner = fov <= 0f ? null : owner;
        }

        // the maps put g-man in as a cycler_actor, which is valve for "a model, good luck". ours has a face.
        internal static bool IsStoryActor(SourceBsp.Entity entity) => entity.Kind is "cycler_actor" or "generic_actor" && IsGman(entity.Keys.Get("model"));

        private static bool IsGman(string model)
        {
            model = model.Replace('\\', '/');
            return model.EndsWith("/gman.mdl", StringComparison.OrdinalIgnoreCase) || model.EndsWith("/gman_high.mdl", StringComparison.OrdinalIgnoreCase);
        }

        private static void ReplaceModel(Actor actor)
        {
            foreach (var part in actor.Object.GetComponentsInChildren<Renderer>(true)) part.enabled = false;
            foreach (var part in actor.Object.GetComponentsInChildren<Collider>(true)) part.enabled = false;
        }

        // where a named spot on something is right now, wherever its skeleton comes from.
        private bool AttachmentPoint(Actor actor, string name, out Vector3 at)
        {
            at = default;
            if (name.Length == 0 || actor == null) return false;
            var body = BodyObject(actor);
            if (body.GetComponentInChildren<Studio.StudioRig>() is { } studio && studio.Attachment(name, out at, out _)) return true;
            var point = body.GetComponentInChildren<SourceRig>()?.Attachment(name);
            if (!point && !actor.Npc) point = visualGeometry?.Rig(actor.Object, actor.Entity.Keys.Get("model"), (int)actor.Entity.Keys.Number("skin"))?.Attachment(name);
            if (!point) point = FindChildRecursive(body.transform, name);
            if (!point) return false;
            at = point.position;
            return true;
        }

        // server/hl2/script_intro.cpp and client/hl2/c_script_intro.cpp
        internal sealed class Intro : Logic
        {
            private int next = -1, queued = -1, queuedNext = -1;
            private float blendStart, blendEnd;
            private float fov, zoomFrom, zoomTo, zoomStart, zoomEnd = -1f;
            private float fadeFrom, fadeTo, fadeStart, fadeTime = .01f;
            private Color fadeColor = Color.clear;
            private Actor camera;
            private Pose shot;
            private bool aimed;
            private SourceIntroView view;

            internal bool Active { get; private set; }
            internal int Mode { get; private set; }
            internal int NextMode => Time.time < blendEnd ? next : Mode;
            internal float Along => Time.time < blendEnd ? Mathf.InverseLerp(blendStart, blendEnd, Time.time) : 0f;
            internal float ShotFov { get; private set; }
            internal Color Fade
            {
                get
                {
                    var color = fadeColor;
                    color.a = Mathf.Lerp(fadeFrom, fadeTo, Mathf.Clamp01((Time.time - fadeStart) / fadeTime)) / 255f;
                    return color;
                }
            }

            // a camera sitting on 0 0 0 means "draw nothing", which valve used on purpose.
            internal bool Shot(out Pose pose)
            {
                if (camera is { Removed: false } && camera.Object) shot = new Pose(BodyObject(camera).transform.position, FacingOf(camera));
                pose = shot;
                return aimed;
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                float.TryParse(parameter, NumberStyles.Float, CultureInfo.InvariantCulture, out float number);
                switch (input)
                {
                    case "activate":
                        Active = true;
                        Map.ActiveIntro = this;
                        if (!view) view = Map.gameObject.AddComponent<SourceIntroView>();
                        view.Bind(Map);
                        return true;
                    case "deactivate": Close(); return true;
                    case "setcameraviewentity":
                        if (parameter.Length == 0) return true;
                        if (Map.FindTarget(parameter, activator, caller) is not { } found)
                        {
                            Log.Warn($"[Source] script_intro {Keys.Get("targetname")} lost its camera '{parameter}'.");
                            return true;
                        }
                        camera = found;
                        aimed = found.Object.transform.position.sqrMagnitude > .0001f;
                        return true;
                    case "setblendmode":
                        Mode = next = (int)number;
                        blendStart = blendEnd = Time.time;
                        queued = -1;
                        return true;
                    case "setnextblendmode": queuedNext = (int)number; return true;
                    case "setnextblendtime":
                        if (queued >= 0) Mode = queued;
                        if (queuedNext < 0)
                        {
                            Log.Warn("[Source] script_intro got a blend time and nothing to blend to.");
                            queuedNext = Mode;
                        }
                        next = queued = queuedNext;
                        queuedNext = -1;
                        blendStart = Time.time;
                        blendEnd = Time.time + number;
                        return true;
                    case "setfov":
                        if (fov != number) ShotFov = number;
                        fov = zoomFrom = number;
                        return true;
                    case "setnextfov": zoomTo = number; return true;
                    case "setfovblendtime":
                        zoomFrom = Time.time <= zoomEnd ? Zoom() : fov > 0f ? fov : Map.PlayerFov;
                        zoomStart = Time.time;
                        zoomEnd = Time.time + number;
                        return true;
                    case "fadeto":
                        var parts = parameter.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length < 2 || !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float alpha) ||
                            !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float duration))
                        {
                            Log.Warn($"[Source] script_intro can't fade to '{parameter}'. it wants an alpha and a time.");
                            return true;
                        }
                        if (alpha == fadeTo) return true;
                        fadeFrom = Fade.a * 255f;
                        fadeTo = alpha;
                        fadeStart = Time.time;
                        fadeTime = duration > 0f ? duration : .01f;
                        return true;
                    case "setfadecolor":
                        if (TryVector(parameter, out var color)) fadeColor = new Color(color.x / 255f, color.y / 255f, color.z / 255f);
                        return true;
                    default: return false;
                }
            }

            private float Zoom()
            {
                float along = zoomEnd > zoomStart ? Mathf.Clamp01((Time.time - zoomStart) / (zoomEnd - zoomStart)) : 1f;
                return Mathf.Lerp(zoomFrom, zoomTo, Number("alternatefovchange") != 0f ? Mathf.SmoothStep(0f, 1f, along) : along);
            }

            internal override void Tick()
            {
                if (blendEnd > blendStart && Time.time >= blendEnd)
                {
                    Mode = next;
                    blendStart = blendEnd = Time.time;
                    queued = -1;
                }
                if (zoomEnd < 0f) return;
                ShotFov = Zoom();
                if (Time.time >= zoomEnd) zoomEnd = -1f;
            }

            private void Close()
            {
                Active = false;
                if (Map.ActiveIntro == this) Map.ActiveIntro = null;
                if (view) Destroy(view);
                view = null;
            }

            internal override void Removed() => Close();
        }
    }
}
