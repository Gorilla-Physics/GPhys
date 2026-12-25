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
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        internal sealed class GlowFx
        {
            internal GameObject Object;
            internal MeshRenderer Renderer;
            internal Material Material;
            internal float Horizontal = 1f, Vertical = 1f, MinDist, MaxDist, OuterMaxDist, Hdr = 1f;
            internal Color Color = Color.white;
            internal bool Directional, Visible;
        }

        private readonly List<Actor> glowActors = new();
        private readonly List<Actor> lodActors = new();

        // server/lightglow.cpp:47-136 and client/c_lightglow.cpp:15-211: a camera-facing glow scaled by view distance.
        private void BindLightGlow(Actor actor)
        {
            if (actor.Glow != null || visualGeometry == null || actor.Removed || !actor.Object) return;
            var keys = actor.Entity.Keys;
            keys.TryGetVector("rendercolor", out var rgb);
            var glow = new GlowFx
            {
                Horizontal = keys.Number("HorizontalGlowSize", 1f),
                Vertical = keys.Number("VerticalGlowSize", 1f),
                MinDist = keys.Number("MinDist"),
                MaxDist = keys.Number("MaxDist"),
                OuterMaxDist = keys.Number("OuterMaxDist"),
                Hdr = keys.Number("HDRColorScale", 1f),
                Directional = (actor.Entity.SpawnFlags & 1) != 0,
                Color = new Color(rgb.x / 255f, rgb.y / 255f, rgb.z / 255f, 1f)
            };
            actor.Glow = glow;
            glowActors.Add(actor);
            var material = visualGeometry.MapVisual("sprites/light_glow02_add_noz", ".vmt");
            if (!material) return;
            material.SetFloat("_SourceUnlit", 1);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0);
            material.renderQueue = (int)RenderQueue.Transparent;
            var obj = new GameObject("source light glow");
            obj.transform.SetParent(actor.Object.transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var billboard = obj.AddComponent<Billboard>();
            billboard.flipLookat = true;
            renderer.enabled = false;
            glow.Object = obj;
            glow.Renderer = renderer;
            glow.Material = material;
        }

        // client/c_lightglow.cpp:15-39: fade in from MinDist to MaxDist, then fade out to OuterMaxDist.
        internal void UpdateGlows(Vector3 viewPosition)
        {
            foreach (var actor in glowActors)
            {
                var glow = actor.Glow;
                if (glow == null || actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                if (!glow.Renderer) continue;
                Vector3 toView = viewPosition - actor.Object.transform.position;
                float distance = toView.magnitude;
                float dist = distance / SourceBsp.Units;
                float fade;
                if (glow.OuterMaxDist > glow.MaxDist && dist > glow.MaxDist)
                    fade = Mathf.Clamp01(1f - (dist - glow.MaxDist) / Mathf.Max(.0001f, glow.OuterMaxDist - glow.MaxDist));
                else
                    fade = Mathf.Clamp01((dist - glow.MinDist) / Mathf.Max(.0001f, glow.MaxDist - glow.MinDist));
                if (glow.Directional && distance > 1e-4f &&
                    Vector3.Dot(toView / distance, actor.Object.transform.forward) < 0f) fade = 0f;
                glow.Visible = fade > .001f && glow.Horizontal > 0f && glow.Vertical > 0f;
                glow.Renderer.enabled = glow.Visible;
                if (!glow.Visible) continue;
                // glow_overlay.cpp:329-350 draws the quad 100 HU in front of the eye: keep that angular size.
                float scale = distance / 50f;
                glow.Object.transform.localScale = new Vector3(glow.Horizontal * scale, glow.Vertical * scale, 1f);
                glow.Material.SetVector("_SourceTint", glow.Color * glow.Hdr);
                glow.Material.SetFloat("_Opacity", fade * glow.Color.a);
            }
        }

        // server/lightglow.cpp:124-127 InputColor
        private bool GlowInput(Actor actor, string input, string parameter)
        {
            if (actor.Entity.Kind != "env_lightglow" || input != "color") return false;
            var glow = actor.Glow;
            if (glow == null) return true;
            var parts = parameter.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            float red = 0f, green = 0f, blue = 0f;
            if (parts.Length > 0) TryNumber(parts[0], out red);
            if (parts.Length > 1) TryNumber(parts[1], out green);
            if (parts.Length > 2) TryNumber(parts[2], out blue);
            glow.Color = new Color(Mathf.Clamp01(red / 255f), Mathf.Clamp01(green / 255f), Mathf.Clamp01(blue / 255f), 1f);
            return true;
        }

        // server/func_lod.cpp:36-107: DisappearDist hides the brush with view distance, a nonzero Solid key makes it non-solid.
        private void BindFuncLod(Actor actor)
        {
            if (lodActors.Contains(actor) || !actor.Object) return;
            var keys = actor.Entity.Keys;
            actor.LodDistance = Mathf.Max(0f, keys.Number("DisappearDist")) * SourceBsp.Units;
            if (keys.Number("solid") != 0f)
                foreach (var collider in actor.Object.GetComponentsInChildren<Collider>())
                    if (!collider.isTrigger) collider.enabled = false;
            lodActors.Add(actor);
        }

        internal void UpdateLods(Vector3 viewPosition)
        {
            foreach (var actor in lodActors)
            {
                if (actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                var renderer = actor.Object.GetComponentInChildren<Renderer>();
                if (!renderer) continue;
                var bounds = renderer.bounds;
                float distance = Vector3.Distance(viewPosition, bounds.ClosestPoint(viewPosition));
                renderer.enabled = actor.LodDistance <= 0f || distance <= actor.LodDistance;
            }
        }
    }
}
