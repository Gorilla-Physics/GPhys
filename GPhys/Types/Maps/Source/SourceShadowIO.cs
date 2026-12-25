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

namespace GPhys.Types.Maps.Source
{
    using System.Collections.Generic;
    using GPhys.Types.Maps.GoldSrc;
    using UnityEngine;
    using UnityEngine.Rendering;

    internal sealed partial class SourceGeometry
    {
        internal Material ProjectedShadowMaterial()
        {
            var mask = content.ShadowMask();
            if (!mask) return null;
            var material = Own(new Material(SurfaceMaterial("decals/simpleshadow", -1)));
            material.SetTexture(GoldSrcGeometry.BaseMap, Own(mask));
            material.SetFloat("_SourceUnlit", 1);
            material.SetFloat("_SourcePremultiplyOpacity", 1);
            // the vmt never says $translucent, because the shadow shader only ever looks at alpha.
            // without this you get everything around the shadow, and not the shadow.
            material.SetFloat("_SourceSolidAlpha", 0);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_SrcBlend", (float)BlendMode.DstColor);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.renderQueue = (int)RenderQueue.Transparent + 2;
            return material;
        }
    }

    internal sealed partial class SourceContent
    {
        // the shadow shader modulates the receiver. premultiply the installed mask once.
        internal Texture2D ShadowMask()
        {
            var data = Read("materials/decals/simpleshadow.vtf");
            if (data == null || !ReadVtf(data, out var info) || info.Width > 1024 || info.Height > 1024) return null;
            var source = DecodeVtf(data, true, keepReadable: true);
            if (!source) return null;
            try
            {
                var pixels = source.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    byte alpha = pixels[i].a;
                    pixels[i] = new Color32(alpha, alpha, alpha, alpha);
                }
                var mask = new Texture2D(source.width, source.height, TextureFormat.RGBA32, true, true)
                {
                    name = "decals/simpleshadow", wrapMode = TextureWrapMode.Clamp
                };
                mask.SetPixels32(pixels);
                mask.Apply(true, true);
                return mask;
            }
            finally { Object.Destroy(source); }
        }
    }

    internal sealed partial class SourceEntityIO
    {
        private sealed class ShadowSettings
        {
            internal Vector3 Direction = SourceBsp.Direction(new Vector3(.2f, .2f, -2)).normalized;
            internal Vector3 Tint = Vector3.one * (64f / 255);
            internal float Distance = 50;
            internal bool Disabled;
        }

        private sealed class Caster
        {
            internal Actor Actor;
            internal Transform Root;
            internal Renderer[] Parts;
            internal MeshRenderer Shadow;
            internal float Retry;
        }

        private readonly Dictionary<Actor, ShadowSettings> shadowControls = new();
        private readonly List<Caster> casters = new();
        private ShadowSettings shadowState;
        private Material shadowMaterial;
        private MaterialPropertyBlock shadowBlock;
        private Mesh shadowQuad;
        private int nextCaster;

        // server/shadowcontrol.cpp:47-58,72-130. zero angles in a keyvalue and in an input differ.
        private void BindShadowControl(Actor actor)
        {
            var keys = actor.Entity.Keys;
            var state = new ShadowSettings
            {
                Distance = keys.Number("distance", 50),
                Disabled = keys.Number("disableallshadows") != 0
            };
            if (keys.TryGetVector("angles", out var angles))
                state.Direction = angles == Vector3.zero ? ShadowForward("80 30 0") : keys.Rotation * Vector3.forward;
            else if (keys.TryGetVector("direction", out var dir)) state.Direction = SourceBsp.Direction(dir).normalized;
            if (SourceContent.TryVector(keys.Get("color"), out var rgb)) state.Tint = rgb / 255f;
            shadowControls.Add(actor, state);
        }

        private static Vector3 ShadowForward(string angles) =>
            new MapEntity { ["angles"] = angles }.Rotation * Vector3.forward;

        // client/c_shadowcontrol.cpp:50-56 applies all four parameters together.
        internal void ActivateShadows(IEnumerable<Actor> group, SourceGeometry geometry)
        {
            if (shadowControls.Count == 0) return;
            visualGeometry ??= geometry;
            foreach (var actor in group)
            {
                if (actor.Removed || actor.TemplateOnly) continue;
                if (shadowControls.TryGetValue(actor, out var state)) ApplyShadows(state);
                if (actor.Entity.Kind is "prop_physics" or "prop_physics_override" or "prop_physics_multiplayer" or
                    "prop_physics_respawnable" or "prop_dynamic" or "prop_dynamic_override" or "prop_ragdoll")
                    casters.Add(new Caster { Actor = actor });
            }
        }

        private void ApplyShadows(ShadowSettings state)
        {
            shadowState = state;
            if (!shadowMaterial && visualGeometry != null)
            {
                shadowMaterial = visualGeometry.ProjectedShadowMaterial();
                shadowQuad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                shadowBlock = new MaterialPropertyBlock();
            }
            if (shadowMaterial) shadowMaterial.SetVector("_SourceTint", state.Tint);
            if (state.Disabled || state.Distance <= 0)
                foreach (var caster in casters)
                    if (caster.Shadow) caster.Shadow.enabled = false;
        }

        // server/shadowcontrol.cpp:51-58,142 and client/clientshadowmgr.cpp:1482,1655,1705.
        private bool ShadowInput(Actor actor, string input, string value)
        {
            if (!shadowControls.TryGetValue(actor, out var state)) return false;
            switch (input)
            {
                case "color":
                    if (SourceContent.TryVector(value, out var color)) state.Tint = color / 255f;
                    break;
                case "direction":
                    if (SourceContent.TryVector(value, out var direction)) state.Direction = SourceBsp.Direction(direction).normalized;
                    break;
                case "setangles": state.Direction = ShadowForward(value); break;
                case "setdistance":
                    if (TryNumber(value, out float distance)) state.Distance = distance;
                    break;
                case "setshadowsdisabled": state.Disabled = TryNumber(value, out float enabled) ? enabled != 0 :
                        value.Equals("true", System.StringComparison.OrdinalIgnoreCase); break;
                default: return false;
            }
            ApplyShadows(state);
            return true;
        }

        // client/clientshadowmgr.cpp:2284-2372. use the simple mask on a receiver plane, no render-target atlas.
        internal void UpdateShadows(Vector3 viewer)
        {
            if (!shadowMaterial || shadowState.Disabled || shadowState.Distance <= 0) return;
            int remaining = Mathf.Min(casters.Count, 64);
            while (remaining-- > 0 && casters.Count > 0)
            {
                if (nextCaster >= casters.Count) nextCaster = 0;
                var caster = casters[nextCaster];
                var actor = caster.Actor;
                if (actor.Removed || !actor.Object)
                {
                    if (caster.Shadow)
                    {
                        caster.Shadow.enabled = false;
                        Destroy(caster.Shadow.gameObject);
                    }
                    casters.RemoveAt(nextCaster);
                    continue;
                }
                nextCaster++;
                if (caster.Shadow) caster.Shadow.enabled = false;
                var root = MapActorTransform(actor);
                if (!root || !root.gameObject.activeInHierarchy || actor.ShadowsDisabled ||
                    (root.position - viewer).sqrMagnitude > 64 * 64) continue;
                if (caster.Root != root || ((caster.Parts == null || caster.Parts.Length == 0 || !caster.Parts[0]) && Time.time >= caster.Retry))
                {
                    caster.Root = root;
                    caster.Parts = root.GetComponentsInChildren<Renderer>(true);
                    caster.Retry = Time.time + 1;
                }
                Bounds bounds = default;
                bool visible = false;
                foreach (var part in caster.Parts)
                {
                    if (!part || !part.enabled || !part.gameObject.activeInHierarchy ||
                        part.shadowCastingMode == ShadowCastingMode.Off || part is not (MeshRenderer or SkinnedMeshRenderer)) continue;
                    if (!visible) bounds = part.bounds;
                    else bounds.Encapsulate(part.bounds);
                    visible = true;
                }
                if (!visible) continue;
                ProjectShadow(caster, bounds);
            }
        }

        private void ProjectShadow(Caster caster, Bounds bounds)
        {
            var direction = shadowState.Direction;
            if (direction.sqrMagnitude < .001f) return;
            Vector3 size = bounds.size;
            float radius = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(direction.x), Mathf.Abs(direction.y), Mathf.Abs(direction.z)));
            float distance = shadowState.Distance * SourceBsp.Units;
            float nearest = distance + radius;
            RaycastHit surface = default;
            int count = Physics.RaycastNonAlloc(bounds.center, direction, shadowHits, nearest,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = shadowHits[i];
                if (hit.distance >= nearest || hit.collider.transform.IsChildOf(caster.Root) ||
                    !hit.collider.transform.IsChildOf(transform) || hit.collider.attachedRigidbody) continue;
                nearest = hit.distance;
                surface = hit;
            }
            if (!surface.collider) return;
            if (!caster.Shadow)
            {
                var obj = new GameObject("projected map shadow");
                obj.transform.SetParent(transform, false);
                obj.AddComponent<MeshFilter>().sharedMesh = shadowQuad;
                caster.Shadow = obj.AddComponent<MeshRenderer>();
                caster.Shadow.shadowCastingMode = ShadowCastingMode.Off;
                caster.Shadow.receiveShadows = false;
                caster.Shadow.sharedMaterial = shadowMaterial;
            }
            var shadow = caster.Shadow;
            var normal = surface.normal;
            var up = Vector3.ProjectOnPlane(Mathf.Abs(normal.z) > .9f ? Vector3.up : Vector3.forward, normal);
            shadow.transform.SetPositionAndRotation(surface.point + normal * .002f, Quaternion.LookRotation(-normal, up));
            float padding = 10 * SourceBsp.Units;
            shadow.transform.localScale = new Vector3(size.x + padding, (Mathf.Abs(normal.y) > .7f ? size.z : size.y) + padding, 1);
            shadowBlock.SetFloat("_Opacity", Mathf.Clamp01(1 - (nearest - radius) / distance));
            shadow.SetPropertyBlock(shadowBlock);
            shadow.enabled = true;
        }

        private readonly RaycastHit[] shadowHits = new RaycastHit[16];
    }
}
