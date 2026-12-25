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
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed partial class GoldSrcVisualEffects : MonoBehaviour
    {
        private sealed class Effect
        {
            internal GoldSrcActor Actor;
            internal MeshRenderer Sprite;
            internal LineRenderer Beam;
            internal BeamState Bolt;
            internal ParticleSystem Particles;
            internal Texture2D[] Frames;
            internal bool Active;
            internal int Frame = -1;
            internal float Started, NextPulse;
        }

        private readonly Dictionary<GoldSrcActor, Effect> effects = new();
        private readonly Dictionary<(string, Color, bool), (Texture2D[], bool)> sprites = new();
        private readonly List<Object> owned = new();
        private GoldSrcEntityIO io;
        private string[] directories;
        private Shader shader;
        private GoldSrcGlassShards glass;
        private Material glassMaterial;
        private bool checkedGlass;

        internal static bool Handles(string name) => name is "env_sprite" or "env_glow" or "cycler_sprite" or "env_beam" or
            "env_laser" or "env_spark" or "env_bubbles" or "env_smoker" or "env_funnel" or "env_shooter" or "gibshooter" or "env_blood" or "env_render";

        internal void Initialize(GoldSrcEntityIO graph, string[] gameDirectories, Shader mapShader)
        {
            io = graph;
            directories = gameDirectories;
            shader = mapShader;
        }

        internal void BreakGlass(Bounds bounds, Vector3 launch)
        {
            if (!checkedGlass)
            {
                checkedGlass = true;
                foreach (var folder in directories)
                {
                    string path = Path.Combine(folder, "models", "glassgibs.mdl");
                    if (!File.Exists(path)) continue;
                    try { glass = GoldSrcGlassShards.Read(path, owned); break; }
                    catch (Exception error) when (error is IOException or InvalidDataException)
                    { Log.Warn($"[GoldSrc] Could not load glass shards: {error.Message}"); }
                }
                if (glass != null)
                {
                    glassMaterial = Material(glass.Texture, 175, false);
                    glassMaterial.SetFloat("_Cull", (float)CullMode.Off);
                }
            }
            glass?.Emit(transform, bounds, launch, glassMaterial);
        }

        internal void Begin(GoldSrcActor actor)
        {
            if (!Handles(actor.Entity.ClassName) || actor.Entity.ClassName == "env_render") return;
            var entity = actor.Entity;
            bool unnamed = entity.Get("targetname").Length == 0;
            bool enabled = entity.ClassName switch
            {
                "env_sprite" or "cycler_sprite" or "env_beam" or "env_laser" => unnamed || entity.HasFlag(1),
                "env_glow" => true,
                "env_spark" => unnamed || entity.HasFlag(64),
                "env_bubbles" => !entity.HasFlag(1),
                "env_smoker" => unnamed || entity.HasFlag(1),
                _ => false
            };
            if (enabled) Set(actor, GoldSrcUse.On, starting: true);
        }

        internal void Set(GoldSrcActor actor, GoldSrcUse use, bool starting = false)
        {
            var entity = actor.Entity;
            if (entity.ClassName == "env_render")
            {
                if (use != GoldSrcUse.Off) RenderTarget(entity);
                return;
            }
            if (!effects.TryGetValue(actor, out var effect))
            {
                if (use == GoldSrcUse.Off) return;
                effects.Add(actor, effect = Create(actor));
            }
            bool enabled = use == GoldSrcUse.Toggle ? !effect.Active : use == GoldSrcUse.On;
            if (effect.Bolt != null && !SetBeam(effect, enabled, starting)) return;
            effect.Active = enabled;
            effect.Started = Time.time;
            effect.NextPulse = Time.time;
            if (effect.Sprite) effect.Sprite.enabled = enabled;
            if (effect.Particles)
            {
                if (enabled) effect.Particles.Play();
                else effect.Particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (!effect.Particles.main.loop) effect.Active = false;
            }
        }

        private Effect Create(GoldSrcActor actor)
        {
            var entity = actor.Entity;
            var effect = new Effect { Actor = actor };
            string kind = entity.ClassName;
            var visual = new GameObject("BSP " + kind);
            visual.transform.SetParent(actor.transform, false);
            if (kind is "env_sprite" or "env_glow" or "cycler_sprite")
            {
                var (frames, additive) = Frames(entity.Get("model"), Tint(entity));
                effect.Frames = frames;
                if (effect.Frames.Length == 0) return effect;
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.transform.SetParent(visual.transform, false);
                Destroy(quad.GetComponent<Collider>());
                float scale = Mathf.Max(.01f, entity.Number("scale", 1f)) * GoldSrcBsp.UnitsToMetres;
                quad.transform.localScale = new Vector3(effect.Frames[0].width * scale, effect.Frames[0].height * scale, 1f);
                effect.Sprite = quad.GetComponent<MeshRenderer>();
                effect.Sprite.sharedMaterial = Material(effect.Frames[0], Opacity(entity), additive || entity.Number("rendermode") is 3 or 5);
                effect.Sprite.shadowCastingMode = ShadowCastingMode.Off;
                effect.Sprite.lightProbeUsage = LightProbeUsage.Off;
            }
            else if (kind is "env_beam" or "env_laser")
            {
                CreateBeam(effect, visual, entity);
            }
            else
                effect.Particles = MakeParticles(visual, entity, actor.PlayerVolume);
            return effect;
        }

        private ParticleSystem MakeParticles(GameObject visual, MapEntity entity, Collider volume)
        {
            string name = entity.ClassName;
            bool bubbles = name == "env_bubbles", smoke = name == "env_smoker", spark = name == "env_spark";
            bool loop = bubbles || smoke || spark && (entity.HasFlag(32) || entity.HasFlag(64) || entity.Get("targetname").Length == 0);
            var particles = visual.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = loop;
            main.duration = spark ? Mathf.Max(.1f, entity.Number("maxdelay", 1f)) : 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = bubbles ? 2f : smoke ? 1.6f : .8f;
            main.startSpeed = bubbles ? .6f : smoke ? .35f : Mathf.Clamp(entity.Number("m_flVelocity", 180f) * GoldSrcBsp.UnitsToMetres, .5f, 14f);
            main.startSize = bubbles ? .075f : smoke ? .8f : spark ? .065f : .21f;
            main.gravityModifier = bubbles ? -.08f : smoke ? -.03f : .6f;
            main.maxParticles = 140;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = .04f;
            shape.angle = spark ? 75f : 25f;
            if (bubbles && volume)
            {
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.position = visual.transform.InverseTransformPoint(volume.bounds.center);
                shape.scale = volume.bounds.size;
            }
            var emission = particles.emission;
            emission.rateOverTime = loop && !spark ? Mathf.Clamp(entity.Number("density", 12f), 1f, 75f) : 0f;
            if (spark || !loop)
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(entity.Number("m_iGibs", spark ? 22 : 42), 1, 100)) });
            var (textures, _) = Frames(entity.Get("shootmodel"), Tint(entity));
            Color tint = spark ? new Color(1f, .54f, .10f) : bubbles ? new Color(.75f, .9f, 1f) :
                name == "env_blood" ? new Color(.65f, 0f, 0f) : new Color(.68f, .65f, .62f);
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Material(textures.Length == 0 ? Spot(tint) : textures[0], 255, spark);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return particles;
        }

        private void Update()
        {
            foreach (var effect in effects.Values)
            {
                if (!effect.Active || !effect.Actor || effect.Actor.Removed) continue;
                var entity = effect.Actor.Entity;
                if (effect.Sprite && effect.Frames.Length > 1)
                {
                    int frame = Mathf.FloorToInt((Time.time - effect.Started) * Mathf.Max(1f, entity.Number("framerate", 10f)));
                    if (entity.HasFlag(2) && frame >= effect.Frames.Length) { Set(effect.Actor, GoldSrcUse.Off); continue; }
                    frame %= effect.Frames.Length;
                    if (frame != effect.Frame)
                    {
                        effect.Frame = frame;
                        effect.Sprite.sharedMaterial.SetTexture(GoldSrcGeometry.BaseMap, effect.Frames[frame]);
                    }
                }
                if (effect.Beam) UpdateBeam(effect);
                if (effect.Particles && entity.ClassName == "env_spark" && Time.time >= effect.NextPulse)
                {
                    effect.NextPulse = Time.time + Mathf.Max(.15f, entity.Number("maxdelay", 1f));
                    io.Audio?.PlayOneShot($"buttons/spark{UnityEngine.Random.Range(1, 7)}.wav", effect.Actor.transform.position);
                }
            }
        }

        private static Vector3 Anchor(GoldSrcActor actor) => actor.BoundNpc ? actor.BoundNpc.transform.position : actor.transform.position;

        private void RenderTarget(MapEntity entity)
        {
            string target = entity.Get("target");
            if (target.Length == 0) return;
            foreach (var actor in io.Actors)
            {
                if (!actor || actor.Removed || !actor.Entity.Get("targetname").Equals(target, StringComparison.OrdinalIgnoreCase)) continue;
                var flags = (int)entity.Number("spawnflags");
                foreach (var renderer in actor.GetComponentsInChildren<Renderer>())
                {
                    if ((flags & 4) != 0 || !renderer.sharedMaterial) continue;
                    if (!renderer.sharedMaterial.HasProperty("_BspOpacity")) continue;
                    foreach (var material in renderer.materials)
                    {
                        if (!owned.Contains(material)) owned.Add(material);
                        int mode = (int)entity.Number("rendermode");
                        GoldSrcGeometry.ConfigureBrushMaterial(material, Opacity(entity), mode is 3 or 5, mode != 0);
                    }
                }
            }
        }

        private (Texture2D[], bool) Frames(string reference, Color tint, bool rotateBeam = false)
        {
            if (!reference.EndsWith(".spr", StringComparison.OrdinalIgnoreCase)) return (Array.Empty<Texture2D>(), false);
            reference = reference.Replace('\\', '/');
            if (reference.StartsWith('/') || reference.Contains(':') || reference.Contains("..")) return (Array.Empty<Texture2D>(), false);
            if (sprites.TryGetValue((reference, tint, rotateBeam), out var existing)) return existing;
            foreach (string folder in directories)
            {
                string path = Path.Combine(folder, reference);
                if (!File.Exists(path)) continue;
                try
                {
                    var loaded = GoldSrcSprites.Read(path, tint, rotateBeam);
                    owned.AddRange(loaded.Frames);
                    sprites.Add((reference, tint, rotateBeam), loaded);
                    return loaded;
                }
                catch (Exception error) when (error is IOException or InvalidDataException)
                {
                    Log.Warn($"[GoldSrc] Could not decode sprite '{reference}': {error.Message}");
                }
            }
            sprites.Add((reference, tint, rotateBeam), (Array.Empty<Texture2D>(), false));
            return (Array.Empty<Texture2D>(), false);
        }

        private Texture2D Spot(Color color)
        {
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var pixels = new Color32[256];
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                color.a = Mathf.Clamp01(1f - new Vector2((x - 7.5f) / 7.5f, (y - 7.5f) / 7.5f).magnitude);
                pixels[y * 16 + x] = color;
            }
            texture.SetPixelData(pixels, 0);
            texture.Apply(false, true);
            owned.Add(texture);
            return texture;
        }

        private Material Material(Texture texture, byte opacity, bool additive)
        {
            var material = new Material(shader);
            GoldSrcGeometry.ConfigureBrushMaterial(material, opacity, additive, blendAlpha: true);
            material.SetTexture(GoldSrcGeometry.BaseMap, texture);
            material.SetTexture(GoldSrcGeometry.LightMap, Texture2D.whiteTexture);
            owned.Add(material);
            return material;
        }

        private static byte Opacity(MapEntity entity) => (byte)Mathf.Clamp(entity.Number("renderamt", 255f), 0f, 255f);
        private static Color Tint(MapEntity entity) => entity.TryGetVector("rendercolor", out var rgb) && rgb != Vector3.zero
            ? new Color(Mathf.Clamp01(rgb.x / 255f), Mathf.Clamp01(rgb.y / 255f), Mathf.Clamp01(rgb.z / 255f)) : Color.white;

        private void FaceCamera(ScriptableRenderContext _, Camera camera)
        {
            foreach (var effect in effects.Values)
            {
                if (effect.Active && effect.Sprite && effect.Sprite.gameObject.activeInHierarchy)
                    effect.Sprite.transform.rotation = camera.transform.rotation;
                if (effect.Active && effect.Bolt?.EndSprite is MeshRenderer end && end && end.enabled)
                    end.transform.rotation = camera.transform.rotation;
            }
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += FaceCamera;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= FaceCamera;

        private void OnDestroy()
        {
            foreach (var asset in owned)
                if (asset) Destroy(asset);
        }
    }
}
