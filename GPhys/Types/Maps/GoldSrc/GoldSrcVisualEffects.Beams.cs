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

using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed partial class GoldSrcVisualEffects
    {
        private sealed class BeamState
        {
            internal GoldSrcActor Start, End;
            internal MeshRenderer EndSprite;
            internal ParticleSystem Sparks;
            internal Texture2D[] Textures;
            internal Vector3 From, To, LastDecal;
            internal bool Laser, Ring, Fired, HasDecal;
            internal float Lifetime, NextStrike, VisibleUntil, NextTrace;
            internal string StartName, EndName;
            internal int TextureProperty;
        }

        private void CreateBeam(Effect effect, GameObject visual, MapEntity entity)
        {
            bool laser = entity.ClassName == "env_laser";
            var (textures, _) = Frames(entity.Get("texture"), Tint(entity), rotateBeam: true);
            var state = effect.Bolt = new BeamState
            {
                Laser = laser, Ring = !laser && entity.HasFlag(8),
                Lifetime = laser ? 0f : Mathf.Max(entity.Number("life"), entity.HasFlag(8) ? .12f : 0f),
                StartName = entity.Get("LightningStart"),
                EndName = entity.Get(laser ? "LaserTarget" : "LightningEnd"), Textures = textures
            };
            var line = effect.Beam = visual.AddComponent<LineRenderer>();
            line.enabled = false;
            line.positionCount = 2;
            line.widthMultiplier = Mathf.Max(.008f, entity.Number(laser ? "width" : "boltwidth", 10f) * .0019f);
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.useWorldSpace = true;
            line.textureMode = LineTextureMode.Tile;
            var texture = textures.Length == 0 ? Spot(Tint(entity)) : textures[0];
            texture.wrapModeU = TextureWrapMode.Repeat;
            foreach (var frame in textures) frame.wrapModeU = TextureWrapMode.Repeat;
            var particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader)
            {
                var material = new Material(particleShader);
                owned.Add(material);
                state.TextureProperty = Shader.PropertyToID("_BaseMap");
                material.SetTexture(state.TextureProperty, texture);
                material.SetColor("_BaseColor", new Color(1f, 1f, 1f, Opacity(entity) / 255f));
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 2f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.One);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
                line.sharedMaterial = material;
            }
            else
            {
                state.TextureProperty = GoldSrcGeometry.BaseMap;
                line.sharedMaterial = Material(texture, Opacity(entity), true);
            }
            if (entity.HasFlag(128)) line.startColor = new Color(1f, 1f, 1f, 0f);
            if (entity.HasFlag(256)) line.endColor = new Color(1f, 1f, 1f, 0f);
            if (entity.HasFlag(16) || entity.HasFlag(32))
            {
                var sparks = new GameObject("Beam sparks");
                sparks.transform.SetParent(visual.transform, false);
                state.Sparks = MakeParticles(sparks,
                    new MapEntity { ["classname"] = "env_spark", ["targetname"] = "beam sparks" }, null);
                var emission = state.Sparks.emission;
                emission.enabled = false;
            }
            if (laser && entity.Get("EndSprite").Length != 0)
            {
                var (frames, _) = Frames(entity.Get("EndSprite"), Tint(entity));
                if (frames.Length == 0) return;
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.transform.SetParent(visual.transform, false);
                Destroy(quad.GetComponent<Collider>());
                quad.transform.localScale = new Vector3(frames[0].width, frames[0].height, 1f) * GoldSrcBsp.UnitsToMetres;
                state.EndSprite = quad.GetComponent<MeshRenderer>();
                state.EndSprite.sharedMaterial = Material(frames[0], Opacity(entity), true);
                state.EndSprite.shadowCastingMode = ShadowCastingMode.Off;
                state.EndSprite.enabled = false;
            }
        }

        private bool SetBeam(Effect effect, bool on, bool starting)
        {
            var state = effect.Bolt;
            if (effect.Active == on) return false;
            if (state.Lifetime > 0f && !starting && !effect.Actor.Entity.HasFlag(2))
            {
                if (state.Fired) return false;
                state.Fired = true;
            }
            if (on)
            {
                state.NextStrike = Time.time + (state.Lifetime > 0f ? (starting ? 1f : .1f) : 0f);
                state.VisibleUntil = state.NextTrace = 0f;
                state.Start = state.End = null;
                state.HasDecal = false;
            }
            else
            {
                effect.Beam.enabled = false;
                if (state.EndSprite) state.EndSprite.enabled = false;
            }
            return true;
        }

        private void UpdateBeam(Effect effect)
        {
            var state = effect.Bolt;
            var entity = effect.Actor.Entity;
            float time = Time.time;
            bool strike = state.Lifetime > 0f;
            bool newStrike = strike && time >= state.NextStrike;
            bool firstTrace = state.NextTrace <= 0f;
            bool trace = time >= state.NextTrace;
            if (newStrike)
            {
                float interval = Mathf.Max(0f, entity.Number("StrikeTime"));
                state.NextStrike = time + state.Lifetime + (entity.HasFlag(4) ? Random.Range(0f, interval) : interval);
                state.Start = io.FindRandom(state.StartName);
                state.End = io.FindRandom(state.EndName);
                if (ResolveStrike(effect)) state.VisibleUntil = time + state.Lifetime;
            }
            if (!strike)
            {
                if (!state.Start && state.StartName.Length > 0) state.Start = io.Find(state.StartName);
                if (state.Laser && trace) state.End = io.FindRandom(state.EndName) ?? state.End;
                else if (!state.End) state.End = io.Find(state.EndName);
                state.From = Anchor(state.Start ? state.Start : effect.Actor);
                if (state.End) state.To = Anchor(state.End);
            }
            bool visible = strike ? time < state.VisibleUntil : state.End &&
                (state.Laser || state.StartName.Length == 0 || state.Start);
            effect.Beam.enabled = visible;
            if (state.EndSprite) state.EndSprite.enabled = visible;
            if (!visible) return;

            Vector3 to = state.To;
            float damage = entity.Number("damage");
            bool hit = false;
            RaycastHit impact = default;
            if (!state.Ring && (state.Laser || (trace || newStrike) && (damage > 0f || entity.HasFlag(64))))
            {
                hit = Physics.Linecast(state.From, to, out impact, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (hit && state.Laser) to = impact.point;
            }
            if (trace) state.NextTrace = time + .1f;
            if (newStrike || !strike && trace)
            {
                if (damage > 0f && !state.Ring)
                    GameBindings.BeamDamage(gameObject, state.From, hit ? impact.point : to, damage * (strike ? 1f : .1f), impact);
                if (hit && entity.HasFlag(64) && (!state.HasDecal || (state.LastDecal - impact.point).sqrMagnitude > .04f))
                {
                    state.LastDecal = impact.point;
                    state.HasDecal = GameBindings.BeamDecal(impact);
                }
            }
            if (state.Sparks && (newStrike || !strike && (firstTrace || state.Laser && trace)))
            {
                if (!state.Sparks.isPlaying) state.Sparks.Play();
                if (entity.HasFlag(16)) state.Sparks.Emit(new ParticleSystem.EmitParams { position = state.From }, 6);
                if (entity.HasFlag(32)) state.Sparks.Emit(new ParticleSystem.EmitParams { position = to }, 6);
            }
            if (state.EndSprite) state.EndSprite.transform.position = to;
            DrawBeam(effect.Beam, state.From, to, state.Ring, entity.Number("NoiseAmplitude"), time);
            var material = effect.Beam.sharedMaterial;
            if (state.Textures.Length > 0)
            {
                int frame = Mathf.Max(0, (int)(entity.Number("framestart") + (time - effect.Started) * entity.Number("framerate"))) % state.Textures.Length;
                if (effect.Frame != frame)
                {
                    effect.Frame = frame;
                    material.SetTexture(state.TextureProperty, state.Textures[frame]);
                }
            }
            float scroll = entity.Number("TextureScroll");
            if (scroll != 0f)
                material.SetTextureOffset(state.TextureProperty, new Vector2(Mathf.Repeat(time * scroll * .01f, 1f), 0f));
        }

        private bool ResolveStrike(Effect effect)
        {
            var state = effect.Bolt;
            var entity = effect.Actor.Entity;
            if (state.StartName.Length > 0 && !state.Start || state.EndName.Length > 0 && !state.End) return false;
            state.From = Anchor(state.Start ? state.Start : effect.Actor);
            if (state.End)
            {
                state.To = Anchor(state.End);
                return true;
            }
            if (state.Ring) return false;
            float radius = entity.Number("Radius", 256f) * GoldSrcBsp.UnitsToMetres;
            if (radius <= 0f) return false;
            if (!state.Start && !FindSurface(state.From, radius, out state.From)) return false;
            return FindSurface(state.From, radius, out state.To);
        }

        private static bool FindSurface(Vector3 origin, float radius, out Vector3 point)
        {
            for (int i = 0; i < 10; i++)
                if (Physics.Raycast(origin, Random.onUnitSphere, out var hit, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    point = hit.point + hit.normal * .005f;
                    return true;
                }
            point = origin;
            return false;
        }

        private static void BeamNoise(
            float[] values,
            int start,
            int end,
            float amplitude,
            ref uint seed)
        {
            if (end - start < 2)
                return;

            int middle = (start + end) >> 1;

            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;

            float random = (seed & 0xFFFF) / 65535f;
            random = random * 2f - 1f;

            values[middle] =
                (values[start] + values[end]) * .5f +
                random * amplitude;

            BeamNoise(values, start, middle, amplitude * .5f, ref seed);
            BeamNoise(values, middle, end, amplitude * .5f, ref seed);
        }

        private static readonly float[] beamNoise = new float[65];

        private static void DrawBeam(
            LineRenderer line,
            Vector3 from,
            Vector3 to,
            bool ring,
            float noise,
            float time)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;

            if (length <= .0001f)
            {
                line.positionCount = 2;
                line.SetPosition(0, from);
                line.SetPosition(1, to);
                return;
            }

            Vector3 direction = delta / length;

            Vector3 side = Vector3.Cross(
                direction,
                Mathf.Abs(direction.y) > .95f
                    ? Vector3.forward
                    : Vector3.up).normalized;

            if (ring)
            {
                const int segments = 32;

                line.positionCount = segments + 1;

                Vector3 center = (from + to) * .5f;
                float radius = length * .5f;

                for (int i = 0; i <= segments; i++)
                {
                    float angle = i / (float)segments * Mathf.PI * 2f;

                    line.SetPosition(i, center +
                        (direction * Mathf.Cos(angle) +
                         side * Mathf.Sin(angle)) * radius);
                }

                return;
            }

            if (noise <= 0f)
            {
                line.positionCount = 2;
                line.SetPosition(0, from);
                line.SetPosition(1, to);
                return;
            }

            float units = length / GoldSrcBsp.UnitsToMetres;

            int count = Mathf.Clamp(
                Mathf.NextPowerOfTwo(Mathf.CeilToInt(units / 16f)),
                4, 64);

            line.positionCount = count + 1;

            uint seed = unchecked(
                (uint)line.GetInstanceID() ^
                (uint)Mathf.FloorToInt(time * 20f) * 2654435761u);

            seed |= 1u;

            beamNoise[0] = 0f;
            beamNoise[count] = 0f;

            float amplitude =
                noise * GoldSrcBsp.UnitsToMetres * .1f;

            BeamNoise(beamNoise, 0, count, amplitude, ref seed);

            for (int i = 0; i <= count; i++)
            {
                float t = i / (float)count;

                line.SetPosition(i,
                    Vector3.LerpUnclamped(from, to, t) +
                    side * beamNoise[i]);
            }
        }
        internal sealed class RuntimeBeam : MonoBehaviour
        {
            private LineRenderer line;

            private Transform startEntity;
            private Transform endEntity;

            private Vector3 startPoint;
            private Vector3 endPoint;

            private float noise;

            internal static RuntimeBeam Create(
                Transform parent,
                Material material)
            {
                var obj = new GameObject("GoldSrcBeam");
                obj.transform.SetParent(parent, false);

                var beam = obj.AddComponent<RuntimeBeam>();
                var line = beam.line = obj.AddComponent<LineRenderer>();

                line.useWorldSpace = true;
                line.positionCount = 2;
                line.alignment = LineAlignment.View;
                line.textureMode = LineTextureMode.Tile;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.sharedMaterial = material;
                line.numCapVertices = 0;
                line.numCornerVertices = 0;
                line.enabled = false;

                return beam;
            }

            internal void Configure(
                Vector3 start,
                Vector3 end,
                float width,
                float amplitude,
                Color32 color,
                Transform startEnt = null,
                Transform endEnt = null)
            {
                startPoint = startEnt
                    ? startEnt.InverseTransformPoint(start)
                    : start;

                endPoint = endEnt
                    ? endEnt.InverseTransformPoint(end)
                    : end;

                startEntity = startEnt;
                endEntity = endEnt;

                noise = amplitude;

                line.widthMultiplier =
                    width * GoldSrcBsp.UnitsToMetres * .1f;

                line.startColor = color;
                line.endColor = color;
                line.enabled = true;

                Refresh();
            }

            private void Refresh()
            {
                if (!line || !line.enabled)
                    return;

                Vector3 from = startEntity
                    ? startEntity.TransformPoint(startPoint)
                    : startPoint;

                Vector3 to = endEntity
                    ? endEntity.TransformPoint(endPoint)
                    : endPoint;

                DrawBeam(line, from, to, false, noise, Time.time);
            }

            private void LateUpdate()
            {
                Refresh();
            }

            internal void Stop()
            {
                if (line)
                    line.enabled = false;

                Destroy(gameObject);
            }
        }
    }
}
