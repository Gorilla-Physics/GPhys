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
        internal SourceContent VisualContent => content;

        internal Material MapVisual(string name, string extension)
        {
            name = SourceContent.Normalize(name);
            if (name.StartsWith("materials/")) name = name.Substring(10);
            if (name.EndsWith(extension) || name.EndsWith(".vmt")) name = name.Substring(0, name.Length - 4);
            if (name.Length == 0 || !content.Material(name).Texture) return null;
            var visual = Own(new Material(SurfaceMaterial(name, -1)) { name = name });
            // whoever asked for this mixes their own colours, already linear.
            visual.SetFloat("_SourceGammaTint", 0);
            return visual;
        }

        // source runs a beam's texture along v, unity's lines run along u. without this every light shaft lies on its side.
        internal Material BeamVisual(string name, string extension = ".vmt")
        {
            var material = MapVisual(name, extension);
            if (material && material.GetTexture(GoldSrcGeometry.BaseMap) is Texture2D texture && content.Lengthwise(texture.name) is { } turned)
                material.SetTexture(GoldSrcGeometry.BaseMap, turned);
            return material;
        }
    }

    internal sealed partial class SourceEntityIO
    {
        private SourceGeometry visualGeometry;

        internal void BindVisuals(IEnumerable<Actor> group)
        {
            if (visualGeometry == null) return;
            SourceGeometry.DecalBatch decals = null;
            foreach (var actor in group)
            {
                if (actor.TemplateOnly || !actor.Object || actor.Removed) continue;
                var entity = actor.Entity;
                var keys = entity.Keys;
                if (entity.Kind == "infodecal" && keys.Get("targetname").Length == 0)
                {
                    if (decals == null)
                    {
                        Physics.SyncTransforms();
                        decals = new SourceGeometry.DecalBatch();
                    }
                    visualGeometry.ProjectDecal(entity, actor.Object.transform.position, decals);
                    actor.Removed = true;
                }
                else if (entity.Kind == "point_spotlight") BindSpotlight(actor);
                else if (entity.Kind is "env_sprite" or "env_sprite_oriented") BindSprite(actor);
                else if (entity.Kind is "keyframe_rope" or "move_rope")
                {
                    var next = Find(keys.Get("NextKey"));
                    if (next == null || next == actor || !next.Object) continue;
                    string name = keys.Get("RopeMaterial");
                    var material = visualGeometry.BeamVisual(name.Length == 0 ? "cable/cable" : name);
                    if (!material) continue;
                    var obj = new GameObject("source cable");
                    obj.SetActive(false);
                    obj.transform.SetParent(actor.Object.transform, false);
                    var rope = obj.AddComponent<Rope>();
                    actor.Cable = rope;
                    rope.RopeMaterial = material;
                    rope.UseBaseMap = true;
                    rope.StartPoint = actor.Object.transform;
                    rope.EndPoint = next.Object.transform;
                    // that key counts nodes, our segments are the springs between them.
                    const int ropeSlackFudge = -100, ropeGravity = 1500, gustForce = 50, gustRange = 1000, ropeHull = 2;
                    int nodes = (int)keys.Number("Type", -1) switch { -1 => 5, 0 => 10, 1 => 4, _ => 2 };
                    rope.Segments = nodes - 1;
                    rope.Smoothing = Mathf.Clamp((int)keys.Number("Subdiv", 2), 0, 7);
                    rope.Width = keys.Number("Width", 2) * SourceBsp.Units;
                    // every rope loses 100 units of slack, so a mapper's "0" comes out as a tight cable.
                    rope.Slack = (keys.Number("Slack") + ropeSlackFudge) * SourceBsp.Units;
                    // simple_physics.cpp only applies half of the acceleration.
                    rope.GravityScale = ropeGravity * .5f * SourceBsp.Units / 9.81f;
                    rope.StartSettled = true;
                    rope.ResizeToEndpointDistance = entity.HasFlag(1);
                    rope.Gusts = keys.Number("NoWind") == 0;
                    rope.GustForce = gustForce * .5f * SourceBsp.Units;
                    rope.GustRange = gustRange * SourceBsp.Units;
                    rope.CollisionRadius = ropeHull * SourceBsp.Units;
                    rope.CollisionRoot = transform;
                    float hangs = Vector3.Distance(actor.Object.transform.position, next.Object.transform.position) + rope.Slack;
                    float texels = material.GetTexture(GoldSrcGeometry.BaseMap) is { } cloth ? cloth.width : 1;
                    rope.TextureRepeats = Mathf.Max(.001f, 4f / Mathf.Max(.01f, keys.Number("TextureScale", 1)) * hangs / SourceBsp.Units / texels);
                    rope.ScrollSpeed = keys.Number("ScrollSpeed");
                    rope.Collide = keys.Number("Collide") != 0;
                    rope.Breakable = keys.Number("Breakable") != 0;
                    rope.LockEndPoint = keys.Number("Dangling") == 0;
                    obj.SetActive(true);
                }
                else if (entity.Kind is "env_beam" or "env_laser") BindBeamVisual(actor);
                else if (entity.Kind == "env_lightglow") BindLightGlow(actor);
                // if else if else if else if. the staircase to hell, and there is a switch statement at the bottom laughing at me
                else if (entity.Kind == "point_camera") BindCamera(actor);
                else if (entity.Kind == "func_lod") BindFuncLod(actor);
                else if (entity.Kind == "point_tesla") BindTeslaVisual(actor);
                else if (IsAnimatedProp(actor) && keys.Get("DefaultAnim").Length > 0) AnimateProp(actor, keys.Get("DefaultAnim"), false);
            }
            if (group == actors) BindScreens(gameObject);
            else
                foreach (var actor in group) BindScreens(actor.Object);
        }

        private bool VisualInput(Actor actor, string input, string parameter)
        {
            if (actor.Spotlight && input is "lighton" or "lightoff")
            {
                SetSpotlight(actor, input == "lighton");
                return true;
            }
            if (actor.Entity.Kind == "infodecal" && input is "activate" or "use")
            {
                visualGeometry.ProjectDecal(actor.Entity, actor.Object.transform.position, new SourceGeometry.DecalBatch());
                actor.Removed = true;
                Destroy(actor.Object, .1f);
                return true;
            }
            if (actor.Sprite is { } sprite && sprite.Renderer && SpriteInput(sprite, input, parameter)) return true;
            if (CameraInput(actor, input, parameter)) return true;
            if (actor.Entity.Kind is not ("keyframe_rope" or "move_rope")) return false;
            switch (input)
            {
                case "break":
                    if (actor.Cable) actor.Cable.DetachPoint(0);
                    foreach (var other in actors)
                        if (other.Cable && other.Cable.EndPoint == actor.Object.transform) other.Cable.DetachPoint(1);
                    return true;
                case "setscrollspeed" when actor.Cable:
                    if (TryNumber(parameter, out float speed)) actor.Cable.InputSetScrollSpeed(speed);
                    return true;
                case "setforce" when actor.Cable:
                    actor.Entity.Keys["SetForce"] = parameter;
                    if (actor.Entity.Keys.TryGetVector("SetForce", out var force))
                        actor.Cable.InputSetForce(SourceBsp.Direction(force) * SourceBsp.Units);
                    return true;
                default: return false;
            }
        }

        private void AnimateSprites()
        {
            foreach (var sprite in animatedSprites)
            {
                if (!sprite.Renderer || !sprite.Renderer.enabled || sprite.Speed == 0) continue;
                int before = (int)sprite.Frame;
                sprite.Frame += sprite.Speed * Time.deltaTime;
                if (sprite.Frame >= sprite.Count && sprite.Once)
                {
                    sprite.Renderer.enabled = false;
                    continue;
                }
                sprite.Frame = Mathf.Repeat(sprite.Frame, sprite.Count);
                if ((int)sprite.Frame != before) sprite.SetFrame(visualGeometry.VisualContent, (int)sprite.Frame);
            }
        }
    }
}
