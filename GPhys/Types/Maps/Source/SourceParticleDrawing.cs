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
using Node = GPhys.Types.Maps.Source.SourceParticleLibrary.Node;
using Particle = GPhys.Types.Maps.Source.SourceParticleSystem.Particle;

namespace GPhys.Types.Maps.Source
{
    // CNewParticleEffect. owns a system, its children, and one mesh for every renderer in the family.
    internal sealed class SourceParticleEffect
    {
        private const int MostQuads = 8192;

        private sealed class View
        {
            internal SourceParticleSystem System;
            internal SourceParticleLook Look;
            internal Mesh Mesh;
            internal MeshRenderer Renderer;
            internal float Rate, SecondRate, FadeIn, MinLength, MaxLength, Texel, Scroll, Offset, DrawDistance;
            internal bool Fit, Frames, Square, Raw, ScaleTexture, ScaleScroll, ScaleOffset;
            internal int Kind, Facing, FacingPoint, Slices, ScaleFrom, ScaleTo, Quads;
            internal Vector4 Tail;
        }

        private struct Tie
        {
            internal int Point;
            internal Transform To;
            internal Vector3 Offset;
            internal bool Sideways;
        }

        internal readonly string Name;
        internal readonly SourceParticleSystem System;
        private readonly GameObject holder;
        private readonly List<View> views = new();
        private readonly List<Tie> ties = new();
        private readonly List<Particle> order = new();
        private readonly List<Vector3> points = new();
        private readonly List<Color> colors = new();
        private readonly List<Vector2> uvs = new();
        private readonly List<int> triangles = new();
        private Vector3 eye, right, up, forward;
        private float unseen;
        private readonly float snooze;
        private readonly bool linear;

        internal bool Stopped { get; private set; }
        internal bool Asleep => unseen > snooze;
        internal bool Finished => System.Finished;
        internal int Alive => System.Alive;
        internal int Quads
        {
            get
            {
                int count = 0;
                foreach (var view in views) count += view.Quads;
                return count;
            }
        }

        internal SourceParticleEffect(SourceParticleStore store, SourceBsp bsp, Node definition, Transform parent)
        {
            Name = definition.Name;
            snooze = definition.Number("time to sleep when not drawn", 8f);
            linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            holder = new GameObject("map effect " + Name);
            holder.transform.SetParent(parent, false);
            holder.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            System = new SourceParticleSystem(store.Library, definition, bsp);
            Build(store, System);
        }

        private void Build(SourceParticleStore store, SourceParticleSystem system)
        {
            var look = store.Look(system.Definition.Text("material"));
            system.Sheet = look?.Sheet;
            if (look != null)
                foreach (var node in system.Definition.List("renderers"))
                {
                    int kind = node.Text("functionName").ToLowerInvariant() switch { "render_animated_sprites" => 0, "render_sprite_trail" => 1, "render_rope" => 2, _ => -1 };
                    if (kind < 0) continue;
                    var mesh = new Mesh { name = Name };
                    mesh.MarkDynamic();
                    mesh.indexFormat = IndexFormat.UInt32;
                    var body = new GameObject(system.Definition.Name);
                    body.transform.SetParent(holder.transform, false);
                    body.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = body.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = look.Material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    renderer.enabled = false;
                    views.Add(new View
                    {
                        System = system,
                        Look = look,
                        Mesh = mesh,
                        Renderer = renderer,
                        Kind = kind,
                        Rate = node.Number("animation rate", .1f),
                        SecondRate = node.Number("second sequence animation rate"),
                        Fit = node.Flag("animation_fit_lifetime"),
                        Frames = node.Flag("use animation rate as FPS"),
                        Facing = node.Whole("orientation_type", look.Orientation),
                        FacingPoint = node.Whole("orientation control point", -1),
                        FadeIn = node.Number("length fade in time"),
                        MinLength = node.Number("min length"),
                        MaxLength = node.Number("max length", 2000f),
                        Square = node.Flag("constrain radius to length", true),
                        Raw = node.Flag("ignore delta time"),
                        Tail = node.Tint("tail color and alpha scale factor", Vector4.one),
                        Slices = Mathf.Clamp(node.Whole("subdivision_count", 3), 1, 32),
                        Texel = Mathf.Max(1e-4f, node.Number("texel_size", 4f)),
                        Scroll = node.Number("texture_scroll_rate"),
                        Offset = node.Number("texture_offset"),
                        ScaleFrom = node.Whole("scale CP start", -1),
                        ScaleTo = node.Whole("scale CP end", -1),
                        ScaleTexture = node.Flag("scale texture by CP distance"),
                        ScaleScroll = node.Flag("scale scroll by CP distance"),
                        ScaleOffset = node.Flag("scale offset by CP distance"),
                        DrawDistance = system.Definition.Number("maximum draw distance", 100000f)
                    });
                }
            foreach (var child in system.Children) Build(store, child);
        }

        // point entities look down their z, brushes and props down their x. same story as everywhere else in here.
        internal void Follow(int point, Transform to, bool sideways = false, Vector3 offset = default)
        {
            ties.RemoveAll(tie => tie.Point == point);
            var made = new Tie { Point = point, To = to, Offset = offset, Sideways = sideways };
            ties.Add(made);
            Aim(made);
        }

        internal void Pin(int point, Vector3 at, Quaternion facing)
        {
            ties.RemoveAll(tie => tie.Point == point);
            System.SetPoint(point, SourceParticleSystem.FromWorld(at), SourceBsp.Direction(facing * Vector3.forward), SourceBsp.Direction(facing * Vector3.right), SourceBsp.Direction(facing * Vector3.up));
        }

        private void Aim(in Tie tie)
        {
            if (!tie.To) return;
            Vector3 ahead = tie.Sideways ? tie.To.right : tie.To.forward, side = tie.Sideways ? -tie.To.forward : tie.To.right;
            System.SetPoint(tie.Point, SourceParticleSystem.FromWorld(tie.To.position + tie.To.rotation * tie.Offset), SourceBsp.Direction(ahead), SourceBsp.Direction(side), SourceBsp.Direction(tie.To.up), tie.To);
        }

        internal void Stop()
        {
            Stopped = true;
            System.Stop();
        }

        internal void Remove()
        {
            System.Clear();
            foreach (var view in views) UnityEngine.Object.Destroy(view.Mesh);
            views.Clear();
            if (holder) UnityEngine.Object.Destroy(holder);
        }

        internal void Tick(float dt, Transform camera)
        {
            bool seen = views.Count == 0 || !camera, drawn = false;
            foreach (var view in views)
            {
                drawn |= view.Renderer.enabled;
                seen |= view.Renderer.enabled && view.Renderer.isVisible;
            }
            // nothing out yet means nothing to look at, so looking at the spot has to count.
            if (!seen && !drawn)
            {
                Vector3 way = SourceBsp.World(System.Points[0].Position) - camera.position;
                seen = way.sqrMagnitude < 1f || Vector3.Dot(way.normalized, camera.forward) > .3f;
            }
            unseen = seen || Stopped ? 0f : unseen + dt;
            foreach (var tie in ties) Aim(tie);
            // "time to sleep when not drawn". nobody looks, nobody pays.
            if (!Asleep) System.Simulate(dt);
            if (camera) Draw(camera);
        }

        internal void Draw(Transform camera)
        {
            eye = SourceParticleSystem.FromWorld(camera.position);
            right = SourceBsp.Direction(camera.right);
            up = SourceBsp.Direction(camera.up);
            forward = SourceBsp.Direction(camera.forward);
            foreach (var view in views) Draw(view);
        }

        private void Draw(View view)
        {
            var particles = view.System.Particles;
            view.Quads = 0;
            if (particles.Count == 0 || (view.System.Points[0].Position - eye).magnitude > view.DrawDistance)
            {
                if (view.Renderer.enabled) view.Renderer.enabled = false;
                return;
            }
            view.Look.Animate(Time.time);
            points.Clear();
            colors.Clear();
            uvs.Clear();
            triangles.Clear();
            if (view.Kind == 2) Rope(view, particles);
            else
            {
                order.Clear();
                order.AddRange(particles);
                // glowing things add up the same in any order.
                if (!view.Look.Additive && order.Count > 1) order.Sort((a, b) => (b.Position - eye).sqrMagnitude.CompareTo((a.Position - eye).sqrMagnitude));
                foreach (var particle in order)
                {
                    if (points.Count >= MostQuads * 4) break;
                    if (view.Kind == 1) Streak(view, particle);
                    else Sprite(view, particle);
                }
            }
            view.Quads = triangles.Count / 6;
            view.Mesh.Clear();
            if (view.Quads > 0)
            {
                view.Mesh.SetVertices(points);
                view.Mesh.SetColors(colors);
                view.Mesh.SetUVs(0, uvs);
                view.Mesh.SetTriangles(triangles, 0);
            }
            view.Renderer.enabled = view.Quads > 0;
        }

        // the vertex shader's part of a spritecard. false when it's too faint or too close to bother.
        private bool Size(View view, Particle particle, out float radius, out Color color)
        {
            var look = view.Look;
            radius = particle.Value[SourceParticleSystem.Radius];
            float alpha = Mathf.Clamp01(particle.Value[SourceParticleSystem.Alpha] * particle.Value[SourceParticleSystem.Alpha2]), fade = 1f;
            if (look.Card)
            {
                float distance = (particle.Position - eye).magnitude;
                radius = Mathf.Max(radius, look.MinSize * distance);
                if (radius > look.StartFade * distance) fade = 1f - (radius - look.StartFade * distance) / Mathf.Max(1e-6f, (look.EndFade - look.StartFade) * distance);
                radius = Mathf.Min(radius, look.MaxSize * distance);
            }
            color = look.Plain ? new Color(look.Tint.r, look.Tint.g, look.Tint.b, alpha > 0f ? 1f : 0f) : Shade(view, particle.Color, alpha, fade);
            return radius > 0f && fade > 0f && color.a * 255f >= 1f;
        }

        private Color Shade(View view, Vector3 rgb, float alpha, float fade = 1f)
        {
            var color = new Color(Mathf.Clamp01(rgb.x), Mathf.Clamp01(rgb.y), Mathf.Clamp01(rgb.z));
            if (linear) color = color.linear;
            color *= view.Look.Tint * (view.Look.Bright * fade);
            color.a = alpha * fade;
            return color;
        }

        private static float Cycle(View view, Particle particle, SourceSheet.Sequence sequence)
        {
            float age = view.System.Now - particle.Value[SourceParticleSystem.Born], life = particle.Value[SourceParticleSystem.Life];
            if (view.Fit) return life > 0f ? age / life * view.Rate : 0f;
            return view.Frames && sequence.Span > 0f ? age * view.Rate / sequence.Span : age * view.Rate;
        }

        private void Sprite(View view, Particle particle)
        {
            if (!Size(view, particle, out float radius, out var color)) return;
            Vector3 at = particle.Position, x = right, y = up, z = -forward;
            float roll = particle.Value[SourceParticleSystem.Roll], yaw = particle.Value[SourceParticleSystem.Yaw];
            if (view.Facing == 1)
            {
                Vector3 way = at - eye;
                float distance = way.magnitude;
                if (distance < radius * .5f) return;
                y = Vector3.forward;
                x = Vector3.Cross(way, y).normalized;
                z = Vector3.Cross(x, y);
                if (view.Look.Card && distance < radius * 2f) color *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius * .5f, radius, distance));
            }
            else if (view.Facing == 2)
            {
                x = Vector3.right;
                y = Vector3.down;
                if (view.FacingPoint >= 0 && view.FacingPoint < view.System.Points.Length)
                {
                    x = view.System.Points[view.FacingPoint].Forward;
                    y = view.System.Points[view.FacingPoint].Right;
                }
                yaw = 0f;
            }
            if (yaw != 0f) x = x * Mathf.Cos(yaw) - z * Mathf.Sin(yaw);
            float c = Mathf.Cos(roll) * radius, s = Mathf.Sin(roll) * radius;
            // top left, top right, bottom right, bottom left
            Vector3 a = at - x * (c + s) + y * (c - s), b = at + x * (c - s) + y * (c + s), d = at - x * (c - s) - y * (c + s), e = at + x * (c + s) - y * (c - s);
            Skin(view, particle, a, b, e, d, color, color);
        }

        private void Streak(View view, Particle particle)
        {
            if (!Size(view, particle, out float radius, out var color)) return;
            var system = view.System;
            Vector3 way = particle.Previous - particle.Position;
            float moved = way.magnitude, age = system.Now - particle.Value[SourceParticleSystem.Born];
            float length = moved * (view.Raw || system.Step <= 0f ? 1f : 1f / system.Step) * particle.Value[SourceParticleSystem.Trail];
            if (view.FadeIn > 0f) length *= Mathf.Clamp01(age / view.FadeIn);
            if (length <= 0f) return;
            length = Mathf.Max(view.MinLength, Mathf.Min(view.MaxLength, length));
            way *= length / moved;
            if (view.Square) radius = Mathf.Min(radius, length);
            Vector3 side = Vector3.Cross(particle.Position - eye, way).normalized * (radius * .5f);
            Color tail = Shade(view, Vector3.Scale(particle.Color, view.Tail), color.a * view.Tail.w);
            Vector3 head = particle.Position, end = head + way;
            Skin(view, particle, end + side, end - side, head - side, head + side, tail, color);
        }

        // two looks at once: crossfade between sheet frames, and packed sheets keep two greys per frame on top.
        private void Skin(View view, Particle particle, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color top, Color bottom)
        {
            Vector4 now = SourceSheet.Whole, next = now;
            float blend = 0f;
            var look = view.Look;
            if (look.Sheet != null)
            {
                var sequence = look.Sheet.At(particle.Value[SourceParticleSystem.Sequence]);
                SourceSheet.Sample(sequence, Cycle(view, particle, sequence), out now, out next, out blend);
            }
            if (look.Packed)
            {
                // the four greys in a row are green 0, alpha 0, green 1, alpha 1, and the blend starts half way into the first pair.
                float t = blend * 2f + .5f;
                int first = Mathf.Min(2, (int)t);
                t -= first;
                Quad(a, b, c, d, Half(first < 2 ? now : next, first % 2), top, bottom, 1f - t);
                Quad(a, b, c, d, Half(first < 1 ? now : next, (first + 1) % 2), top, bottom, t);
                return;
            }
            if (!look.Blend) blend = 0f;
            Quad(a, b, c, d, now, top, bottom, 1f - blend);
            Quad(a, b, c, d, next, top, bottom, blend);
        }

        private static Vector4 Half(Vector4 uv, int part) => new(uv.x, (uv.y + part) * .5f, uv.z, (uv.w + part) * .5f);

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector4 uv, Color top, Color bottom, float weight)
        {
            if (weight < .004f) return;
            top.a *= weight;
            bottom.a *= weight;
            int first = points.Count;
            points.Add(SourceBsp.World(a));
            points.Add(SourceBsp.World(b));
            points.Add(SourceBsp.World(c));
            points.Add(SourceBsp.World(d));
            colors.Add(top);
            colors.Add(top);
            colors.Add(bottom);
            colors.Add(bottom);
            uvs.Add(new Vector2(uv.x, uv.y));
            uvs.Add(new Vector2(uv.z, uv.y));
            uvs.Add(new Vector2(uv.z, uv.w));
            uvs.Add(new Vector2(uv.x, uv.w));
            Two(first, first + 1, first + 2, first + 3);
        }

        private void Two(int a, int b, int c, int d)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(d);
        }

        private void Rope(View view, List<Particle> particles)
        {
            if (particles.Count < 2) return;
            var system = view.System;
            float height = view.Look.Height, scale = 1f / (height * view.Texel), scroll = view.Scroll, offset = view.Offset / height;
            if (view.ScaleFrom >= 0 && view.ScaleTo >= 0)
            {
                float distance = (system.PointAt(view.ScaleFrom, system.Now) - system.PointAt(view.ScaleTo, system.Now)).magnitude;
                if (view.ScaleTexture) scale = 1f / (distance * view.Texel + 1e-7f);
                if (view.ScaleScroll) scroll *= distance / height * scale;
                if (view.ScaleOffset) offset += offset * (distance / height);
            }
            float u = offset + scroll / height * system.Now;
            Vector4 uv = SourceSheet.Whole;
            if (view.Look.Sheet != null) SourceSheet.Sample(view.Look.Sheet.At(particles[0].Value[SourceParticleSystem.Sequence]), 0f, out uv, out _, out _);
            for (int i = 0; i + 1 < particles.Count && points.Count < MostQuads * 4; i++)
            {
                Vector4 p1 = Knot(particles[i]), p2 = Knot(particles[i + 1]), p0 = i > 0 ? Knot(particles[i - 1]) : p1 * 2f - p2, p3 = i + 2 < particles.Count ? Knot(particles[i + 2]) : p2 * 2f - p1;
                float run = ((Vector3)(p2 - p1)).magnitude * scale / view.Slices;
                Color from = Paint(particles[i]), to = Paint(particles[i + 1]);
                bool last = i + 2 == particles.Count;
                for (int slice = 0; slice < view.Slices + (last ? 1 : 0); slice++)
                {
                    float t = (float)slice / view.Slices;
                    Vector4 at = Spline(p0, p1, p2, p3, t), ahead = Spline(p0, p1, p2, p3, t + .02f);
                    Vector3 side = Vector3.Cross((Vector3)at - eye, (Vector3)(ahead - at)).normalized * Mathf.Max(0f, at.w);
                    points.Add(SourceBsp.World((Vector3)at + side));
                    points.Add(SourceBsp.World((Vector3)at - side));
                    var color = Color.Lerp(from, to, t);
                    colors.Add(color);
                    colors.Add(color);
                    uvs.Add(new Vector2(uv.x, u));
                    uvs.Add(new Vector2(uv.z, u));
                    u += run;
                    int count = points.Count;
                    if (count >= 4) Two(count - 4, count - 3, count - 1, count - 2);
                }
            }

            static Vector4 Knot(Particle p)
            {
                Vector4 knot = p.Position;
                knot.w = p.Value[SourceParticleSystem.Radius];
                return knot;
            }

            Color Paint(Particle p) => Shade(view, p.Color, Mathf.Clamp01(p.Value[SourceParticleSystem.Alpha] * p.Value[SourceParticleSystem.Alpha2]));
        }

        private static Vector4 Spline(Vector4 a, Vector4 b, Vector4 c, Vector4 d, float t) =>
            .5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
    }

    internal sealed partial class SourceEntityIO
    {
        private readonly List<SourceParticleEffect> effects = new();
        private SourceBsp mapBsp;

        internal SourceParticleEffect Effect(string name)
        {
            var store = visualGeometry?.Effects;
            var definition = store?.Library.Find(name);
            // no episodes installed? the bundle packed a spare.
            if (definition == null && SourceEffects.Has(name)) definition = (store = SourceEffects.Store).Library.Find(name);
            if (definition == null) return null;
            var effect = new SourceParticleEffect(store, mapBsp, definition, transform);
            effects.Add(effect);
            return effect;
        }

        // DispatchParticleEffect
        internal SourceParticleEffect Effect(string name, Vector3 at, Quaternion facing)
        {
            var effect = Effect(name);
            effect?.Pin(0, at, facing);
            return effect;
        }

        private void UpdateEffects(float dt)
        {
            if (effects.Count == 0) return;
            var eye = PlayerEye;
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                var effect = effects[i];
                effect.Tick(dt, eye);
                if (!effect.Finished) continue;
                effect.Remove();
                effects.RemoveAt(i);
            }
        }

        private void DropEffects()
        {
            foreach (var effect in effects) effect.Remove();
            effects.Clear();
        }
    }
}
