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
using GPhys.Types.Maps.GoldSrc;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceGeometry
    {
        internal MeshRenderer BuildSprite(SourceBsp.Entity entity, Transform parent)
        {
            var material = MapVisual(entity.Keys.Get("model"), ".spr");
            if (!material) return null;
            var obj = new GameObject("source sprite");
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var look = content.Material(material.name);
            material.SetFloat("_SourceUnlit", 1);
            material.SetFloat("_SourceGammaTint", 1);
            material.SetFloat("_Cull", (float)CullMode.Off);
            int mode = (int)entity.Keys.Number("rendermode");
            // sprite_dx9.cpp: for these the mapper picks the blending, the material has no say in it.
            if (look.Shader == "sprite" && mode != 0)
            {
                bool adds = mode is 3 or 5 or 8 or 9;
                material.SetFloat("_SrcBlend", (float)(mode == 7 ? BlendMode.OneMinusSrcAlpha : BlendMode.SrcAlpha));
                material.SetFloat("_DstBlend", (float)(adds || mode == 7 ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                material.SetFloat("_SourceNoFog", adds || mode == 7 ? 2 : 0);
                material.SetFloat("_SourceSolidAlpha", 0);
                material.SetFloat("_ZWrite", 0);
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            // a glow is a lens thing. it either reaches your eye or it doesn't, walls never cut pieces out of it.
            if (mode is 3 or 9 && look.Shader == "sprite" || look.Enabled("$ignorez"))
                material.SetFloat("_SourceZTest", (float)CompareFunction.Always);
            if (entity.Kind != "env_sprite_oriented" && look.Parameter("$spriteorientation") != "oriented")
            {
                var billboard = obj.AddComponent<Billboard>();
                billboard.flipLookat = true;
                billboard.upright = look.Parameter("$spriteorientation") is "vp_parallel_upright" or "parallel_upright";
            }
            return renderer;
        }
    }

    internal sealed partial class SourceEntityIO
    {
        private readonly List<MapSprite> animatedSprites = new();
        private readonly List<MapSprite> mapSprites = new();
        private readonly RaycastHit[] glowHits = new RaycastHit[32];
        private int glowTurn;

        internal sealed class MapSprite
        {
            internal MeshRenderer Renderer;
            internal Texture2D Texture;
            internal float Speed, Frame, Scale = 1f;
            internal int Count;
            internal bool Once;
            internal int Mode, Fx;
            internal float Amount = 1f, Hdr = 1f, Proxy = 2f, Seen = 1f, Target = 1f, Offset;
            internal Vector3 Color = Vector3.one;
            internal bool IsGlow => Mode is 3 or 9;

            internal void Resize(float scale)
            {
                Scale = scale > 0 ? scale : 1f;
                ApplySize(1f);
            }

            private void ApplySize(float distance)
            {
                Renderer.transform.localScale = new Vector3(Texture.width, Texture.height, 1f) * (Scale * distance * SourceBsp.Units);
            }

            internal void SetFrame(SourceContent content, int index)
            {
                if (Count <= 1) return;
                var image = content.TextureFrame(Texture.name, index, true);
                if (image) Renderer.sharedMaterial.SetTexture(GoldSrcGeometry.BaseMap, image);
            }

            // StandardGlowBlend in c_sprite.cpp, in its own units.
            internal void Show(float distance, float time)
            {
                float blend = 1f;
                if (IsGlow)
                {
                    const float fullBright = 1200f, noDissipation = 14;
                    blend = Seen * (Fx == noDissipation ? Amount : Mathf.Clamp01(fullBright * fullBright / Mathf.Max(1f, distance * distance)));
                    // mode 3 stays the same size on your screen, 9 stays the same size in the world.
                    if (Mode == 3 && Fx != noDissipation) ApplySize(distance / 200f);
                }
                float alpha = Mathf.Clamp01(Pulse(time));
                Renderer.forceRenderingOff = blend * alpha <= .002f;
                if (Renderer.forceRenderingOff) return;
                var material = Renderer.sharedMaterial;
                Vector3 tint = Color * (blend * Hdr);
                material.SetVector(TintId, new Vector4(tint.x, tint.y, tint.z, 1f));
                material.SetFloat(OpacityId, Mathf.Pow(alpha, 2.2f));
            }

            // the renderfx list from C_BaseEntity::ComputeFxBlend.
            private float Pulse(float time)
            {
                const float step = 1f / 255f;
                float at = time + Offset;
                return Fx switch
                {
                    1 => Amount + 16 * step * Mathf.Sin(at * 2),
                    2 => Amount + 16 * step * Mathf.Sin(at * 8),
                    3 => Amount + 64 * step * Mathf.Sin(at * 2),
                    4 => Amount + 64 * step * Mathf.Sin(at * 8),
                    9 => Mathf.Sin(at * 4) < 0 ? 0 : Amount,
                    10 => Mathf.Sin(at * 16) < 0 ? 0 : Amount,
                    11 => Mathf.Sin(at * 36) < 0 ? 0 : Amount,
                    12 => Mathf.Sin(at * 2) + Mathf.Sin(at * 17) < 0 ? 0 : Amount,
                    13 => Mathf.Sin(at * 16) + Mathf.Sin(at * 23) < 0 ? 0 : Amount,
                    _ => Amount
                };
            }
        }

        private void BindSprite(Actor actor)
        {
            var keys = actor.Entity.Keys;
            var renderer = visualGeometry.BuildSprite(actor.Entity, actor.Object.transform);
            if (!renderer) return;
            var texture = (Texture2D)renderer.sharedMaterial.GetTexture(GoldSrcGeometry.BaseMap);
            var sprite = new MapSprite
            {
                Renderer = renderer, Texture = texture, Speed = keys.Number("framerate"),
                Once = actor.Entity.HasFlag(2), Count = visualGeometry.VisualContent.FrameCount(texture.name),
                Mode = (int)keys.Number("rendermode"), Fx = (int)keys.Number("renderfx"),
                Amount = Mathf.Clamp01(keys.Number("renderamt", 255f) / 255f),
                Hdr = mapBsp != null && mapBsp.HasHdrLighting ? keys.Number("HDRColorScale", 1f) : 1f,
                Proxy = Mathf.Clamp(keys.Number("GlowProxySize", 2f), 0f, 64f), Offset = actors.IndexOf(actor) * .37f
            };
            if (keys.TryGetVector("rendercolor", out var color)) sprite.Color = color / 255f;
            actor.Sprite = sprite;
            sprite.Resize(keys.Number("scale"));
            sprite.Show(0f, Time.time);
            renderer.enabled = sprite.Mode != 10 && (keys.Get("targetname").Length == 0 || actor.Entity.HasFlag(1));
            mapSprites.Add(sprite);
            if (sprite.Count > 1) animatedSprites.Add(sprite);
        }

        private bool SpriteInput(MapSprite sprite, string input, string parameter)
        {
            switch (input)
            {
                case "show": case "turnon": case "start": case "toggle": case "showsprite": case "togglesprite":
                    if (input.StartsWith("toggle", StringComparison.Ordinal) && sprite.Renderer.enabled) goto case "hide";
                    sprite.Frame = 0;
                    sprite.SetFrame(visualGeometry.VisualContent, 0);
                    sprite.Renderer.enabled = true;
                    return true;
                case "hide": case "turnoff": case "stop": case "hidesprite":
                    sprite.Renderer.enabled = false;
                    return true;
                case "setscale":
                    if (TryNumber(parameter, out float scale)) sprite.Resize(scale);
                    return true;
                case "setframerate":
                    if (TryNumber(parameter, out float rate)) sprite.Speed = rate;
                    return true;
                case "alpha": case "setbrightness":
                    if (TryNumber(parameter, out float amount)) sprite.Amount = Mathf.Clamp01(amount / 255f);
                    return true;
                case "color":
                    var parts = parameter.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < 3 && i < parts.Length; i++)
                        if (TryNumber(parts[i], out float channel)) sprite.Color[i] = Mathf.Clamp01(channel / 255f);
                    return true;
                case "colorredvalue": case "colorgreenvalue": case "colorbluevalue":
                    if (TryNumber(parameter, out float value))
                        sprite.Color[input[5] == 'r' ? 0 : input[5] == 'g' ? 1 : 2] = Mathf.Clamp01(value / 255f);
                    return true;
            }
            return false;
        }

        internal void UpdateSprites(Vector3 eye)
        {
            const int turns = 6;
            glowTurn = (glowTurn + 1) % turns;
            for (int i = 0; i < mapSprites.Count; i++)
            {
                var sprite = mapSprites[i];
                if (!sprite.Renderer || !sprite.Renderer.enabled) continue;
                Vector3 at = sprite.Renderer.transform.position;
                if (sprite.IsGlow)
                {
                    if (i % turns == glowTurn) sprite.Target = CanSeeGlow(eye, at, sprite.Proxy) ? 1f : 0f;
                    // pixelvis fades over a sixteenth of a second.
                    sprite.Seen = Mathf.MoveTowards(sprite.Seen, sprite.Target, Time.deltaTime * 16f);
                }
                sprite.Show(Vector3.Distance(eye, at) / SourceBsp.Units, Time.time);
            }
        }

        private bool CanSeeGlow(Vector3 eye, Vector3 glow, float proxy)
        {
            Vector3 ray = glow - eye;
            float near = Mathf.Max(4f, proxy) * SourceBsp.Units, length = ray.magnitude - near;
            if (length <= 0f) return true;
            int count = Physics.RaycastNonAlloc(eye, ray.normalized, glowHits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = glowHits[i].collider;
                if (!hit.transform.IsChildOf(transform) || visualGeometry.SeeThrough.Contains(hit) || !SourceCollision.Shot(hit)) continue;
                // the bulb sits inside its own lamp.
                if (hit is MeshCollider { convex: true } or BoxCollider && hit.bounds.SqrDistance(glow) < near * near) continue;
                return false;
            }
            return true;
        }
    }
}
