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

using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.ShockFamily
{
    internal static class ShockTrooperEffects
    {
        internal const string EffectsPath = "assets/bundledassets/gphys/models/betterstrooper/effects/";
        private const string WeaponPath = "assets/bundledassets/gphys/audio/weapons/";

        private const float GlowIntensity = 3f;

        private const float WideBeamWidth = 60f;
        private const float NarrowBeamWidth = 20f;
        private static readonly Color32 WideColour = new(0, 253, 253, 255);
        private static readonly Color32 NarrowColour = new(255, 255, 157, 255);
        private const float TrailLength = 48f * ShockTrooper.Unit;

        private static Material flareMaterial, beamMaterial, muzzleMaterial;
        private static readonly Dictionary<string, Material> glowing = new();
        private static Mesh quad;
        private static bool precached;

        internal static void Precache()
        {
            if (precached) return;
            precached = true;
            var plugin = Plugin.Instance;
            flareMaterial = plugin.LoadAsset<Material>(EffectsPath + "shock flare.mat");
            beamMaterial = plugin.LoadAsset<Material>(EffectsPath + "shock beam.mat");
            muzzleMaterial = plugin.LoadAsset<Material>(EffectsPath + "shock muzzle flash.mat");
        }

        private static Material Glow(Material basis)
        {
            if (!basis) return null;
            if (glowing.TryGetValue(basis.name, out var material) && material) return material;
            material = new Material(basis) { name = basis.name + " Glow" };
            material.SetColor("_Tint", Color.white * GlowIntensity);
            glowing[basis.name] = material;
            return material;
        }

        private static Material Glow(Material basis, Color32 tint)
        {
            if (!basis) return null;
            string key = basis.name + tint;
            if (glowing.TryGetValue(key, out var material) && material) return material;
            material = new Material(basis) { name = basis.name + " " + tint };
            var hdr = (Color)tint * GlowIntensity;
            hdr.a = 1f;
            material.SetColor("_Tint", hdr);
            glowing[key] = material;
            return material;
        }

        private static Mesh Quad()
        {
            if (quad) return quad;
            quad = new Mesh { name = "ShockSpriteQuad" };
            quad.SetVertices(new List<Vector3>
            {
                new(-.5f, -.5f, 0f), new(-.5f, .5f, 0f), new(.5f, .5f, 0f), new(.5f, -.5f, 0f)
            });
            quad.SetUVs(0, new List<Vector2> { new(0f, 0f), new(0f, 1f), new(1f, 1f), new(1f, 0f) });
            quad.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            quad.SetNormals(new List<Vector3>
            {
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward
            });
            quad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            quad.RecalculateBounds();
            return quad;
        }

        internal static GameObject Sprite(string name, Material basis, float size, Transform parent,
            Color32? tint = null)
        {
            var obj = new GameObject(name);
            if (parent) obj.transform.SetParent(parent, false);
            obj.transform.localScale = Vector3.one * size;
            obj.AddComponent<MeshFilter>().sharedMesh = Quad();
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = tint.HasValue ? Glow(basis, tint.Value) : Glow(basis);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            obj.AddComponent<Billboard>();
            return obj;
        }

        internal static void MuzzleFlash(ShockTrooper owner, Vector3 position)
        {
            Precache();
            if (!muzzleMaterial || !owner) return;
            var flash = Sprite("ShockMuzzleFlash", muzzleMaterial, 24f * ShockTrooper.Unit, null);
            flash.transform.position = position;
            if (owner.gameObject.scene != flash.scene)
                SceneManager.MoveGameObjectToScene(flash, owner.gameObject.scene);
            Object.Destroy(flash, .06f);
        }


        internal static void Spray(GNPC owner, Vector3 origin, Vector3 direction, Material material,
            int count, float speed)
        {
            if (!material || !owner || count <= 0) return;
            for (int i = 0; i < count; i++)
            {
                var shard = Sprite("SporeSpit", material, 6f * ShockTrooper.Unit, null);
                shard.transform.position = origin;
                if (owner.gameObject.scene != shard.scene)
                    SceneManager.MoveGameObjectToScene(shard, owner.gameObject.scene);
                var drift = shard.AddComponent<Drift>();
                drift.velocity = (direction + Random.insideUnitSphere * .5f).normalized *
                    (speed * Random.Range(.5f, 1.3f));
                Object.Destroy(shard, Random.Range(.25f, .6f));
            }
        }

        internal sealed class Drift : MonoBehaviour
        {
            internal Vector3 velocity;

            private void Update()
            {
                velocity += Physics.gravity * (.35f * Time.deltaTime);
                transform.position += velocity * Time.deltaTime;
            }
        }

        internal sealed class SpriteSheet : MonoBehaviour
        {
            private Renderer surface;
            private MaterialPropertyBlock block;
            private int columns, rows, frames;
            private float fps, started;

            internal void Play(int columns, int rows, float fps)
            {
                surface = GetComponent<Renderer>();
                if (!surface) return;
                this.columns = Mathf.Max(1, columns);
                this.rows = Mathf.Max(1, rows);
                this.fps = fps;
                frames = this.columns * this.rows;
                started = Time.time;
                block = new MaterialPropertyBlock();
                Apply(0);
            }

            private void Update()
            {
                if (!surface || frames <= 1) return;
                int frame = Mathf.Min(frames - 1, Mathf.FloorToInt((Time.time - started) * fps));
                Apply(frame);
            }

            private void Apply(int frame)
            {
                float w = 1f / columns, h = 1f / rows;
                surface.GetPropertyBlock(block);
                block.SetVector("_Sprite_ST", new Vector4(w, h, frame % columns * w, 1f - h - frame / columns * h));
                surface.SetPropertyBlock(block);
            }
        }

        internal sealed class ShockBeam : MonoBehaviour
        {
            internal ShockTrooper owner;
            internal Vector3 velocity;

            private GoldSrcVisualEffects.RuntimeBeam wide, narrow;
            private bool spent;

            private void Start()
            {
                Precache();
                if (flareMaterial) Sprite("Core", flareMaterial, 20f * ShockTrooper.Unit, transform);
                wide = MakeBeam(WideBeamWidth, WideColour);
                narrow = MakeBeam(NarrowBeamWidth, NarrowColour);
            }

            private GoldSrcVisualEffects.RuntimeBeam MakeBeam(float width, Color32 colour)
            {
                var beam = GoldSrcVisualEffects.RuntimeBeam.Create(transform, Glow(beamMaterial));
                beam.Configure(transform.position, transform.position - transform.forward * TrailLength,
                    width, 6f, colour, startEnt: transform);
                return beam;
            }

            private void FixedUpdate()
            {
                if (spent) return;
                if (!owner) { Destroy(gameObject); return; }

                float step = velocity.magnitude * Time.fixedDeltaTime;
                var direction = velocity.normalized;
                if (owner.Trace(transform.position, direction, step, .04f, out var hit))
                {
                    Burst(hit);
                    return;
                }
                transform.position += velocity * Time.fixedDeltaTime;
                var tail = transform.position - direction * TrailLength;
                if (wide) wide.Configure(transform.position, tail, WideBeamWidth, 6f, WideColour, startEnt: transform);
                if (narrow) narrow.Configure(transform.position, tail, NarrowBeamWidth, 6f, NarrowColour, startEnt: transform);
            }

            private void Burst(RaycastHit hit)
            {
                spent = true;
                transform.position = hit.point;
                ShockTrooper.DamageTarget(hit.collider, ShockTrooper.BeamDamage, DamageType.Shock, owner);

                var clip = Plugin.Instance.LoadAsset<AudioClip>(WeaponPath + "shock_impact.wav");
                if (clip) AudioSource.PlayClipAtPoint(clip, hit.point, Random.Range(.8f, .9f));

                if (flareMaterial)
                {
                    var flash = Sprite("ShockImpact", flareMaterial, 34f * ShockTrooper.Unit, null);
                    flash.transform.position = hit.point;
                    Object.Destroy(flash, .1f);
                }
                DecalSystem.Project(
    hit,
    "scorch" + Random.Range(1, 3),
    48f * ShockTrooper.Unit);

                if (wide) Destroy(wide.gameObject);
                if (narrow) Destroy(narrow.gameObject);
                Destroy(gameObject, .02f);
            }
        }
    }
}
