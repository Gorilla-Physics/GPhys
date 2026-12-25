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
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using Node = GPhys.Types.Maps.Source.SourceParticleLibrary.Node;
using Random = UnityEngine.Random;

namespace GPhys.Types.Maps.Source
{
    // CParticleCollection. thinks in source units and source axes the whole time, only the renderer knows about unity.
    // HL2: valve's random and noise tables aren't here, so the dice are ours. same ranges, different rolls.
    internal sealed class SourceParticleSystem
    {
        internal const int Life = 1, Radius = 3, Roll = 4, RollSpeed = 5, Tint = 6, Alpha = 7, Born = 8, Sequence = 9, Trail = 10, Id = 11,
            Yaw = 12, SequenceTwo = 13, Alpha2 = 16, Pitch = 20, Fields = 24;
        private const int MostPoints = 64;
        private const float Tau = Mathf.PI * 2f;

        internal sealed class Particle
        {
            internal Vector3 Position, Previous, Color, FirstColor;
            internal readonly float[] Value = new float[Fields], First = new float[Fields];
            internal bool Dead;
            internal Transform Bone;
            internal Vector3 OnBone, BoneWas;
        }

        internal struct Point
        {
            internal Vector3 Position, Was, Forward, Right, Up;
            internal Transform Model;
        }

        private struct Operator
        {
            internal Action<float> Run;
            internal bool Early;
            internal float FadeIn, FullIn, FadeOut, GoneOut, Period;
        }

        private struct Starter
        {
            internal Action<Particle> Run;
            internal int Writes;
            internal bool Late;
        }

        internal readonly Node Definition;
        internal readonly List<Particle> Particles = new();
        internal readonly List<SourceParticleSystem> Children = new();
        internal readonly Point[] Points;
        internal readonly int Most;
        internal float Now, Step, LastStep = .05f;
        internal int HighestPoint;

        private readonly SourceParticleLibrary library;
        private readonly SourceBsp bsp;
        private readonly List<Operator> operators = new();
        private readonly List<(Operator Op, Func<Particle, float, Vector3> Force)> forces = new();
        private readonly List<(Operator Op, Func<Particle, bool> Hold)> constraints = new();
        private readonly List<Starter> starters = new();
        private readonly List<(Operator Op, Func<float, bool> Emit)> emitters = new();
        private readonly List<bool> emitting = new();
        private static readonly Stack<Particle> spare = new();
        private readonly float maxStep;
        private readonly int group, dice = Random.Range(0, 2048);
        private bool started, stopped;
        private int born;

        internal SourceParticleSystem(SourceParticleLibrary library, Node definition, SourceBsp bsp, float delay = 0f, int depth = 0)
        {
            this.library = library;
            this.bsp = bsp;
            Definition = definition;
            Now = -Mathf.Max(0f, delay);
            Points = new Point[MostPoints];
            for (int i = 0; i < MostPoints; i++) Points[i] = new Point { Forward = Vector3.right, Right = Vector3.down, Up = Vector3.forward };
            Most = Mathf.Clamp(definition.Whole("max_particles", 1000), 0, 5000);
            maxStep = definition.Number("maximum time step", .1f);
            if (maxStep <= 0f) maxStep = .1f;
            group = definition.Whole("group id");
            foreach (var node in definition.List("initializers")) AddStarter(node);
            foreach (var node in definition.List("emitters")) AddEmitter(node);
            int index = 0;
            foreach (var node in definition.List("operators")) AddOperator(node, 17 * index++);
            foreach (var node in definition.List("forces")) AddForce(node);
            foreach (var node in definition.List("constraints")) AddConstraint(node);
            if (depth >= 8) return;
            foreach (var link in definition.List("children"))
                if (link.Values.TryGetValue("child", out var value) && value is Node child)
                    Children.Add(new SourceParticleSystem(library, child, bsp, link.Number("delay"), depth + 1));
        }

        internal int Alive
        {
            get
            {
                int count = Particles.Count;
                foreach (var child in Children) count += child.Alive;
                return count;
            }
        }

        internal bool Finished
        {
            get
            {
                if (Particles.Count > 0 || !stopped && (Now < 0f || !started || emitting.Contains(true))) return false;
                foreach (var child in Children) if (!child.Finished) return false;
                return true;
            }
        }

        internal void SetPoint(int index, Vector3 position, Vector3 forward, Vector3 right, Vector3 up, Transform model = null)
        {
            if ((uint)index >= MostPoints) return;
            ref var point = ref Points[index];
            point.Position = position;
            point.Forward = forward;
            point.Right = right;
            point.Up = up;
            point.Model = model;
            HighestPoint = Mathf.Max(HighestPoint, index);
            foreach (var child in Children) child.SetPoint(index, position, forward, right, up, model);
        }

        private void MovePoint(int index, Vector3 position)
        {
            if ((uint)index >= MostPoints) return;
            Points[index].Position = position;
            HighestPoint = Mathf.Max(HighestPoint, index);
            foreach (var child in Children) child.MovePoint(index, position);
        }

        // StopEmission. whoever is already out gets to finish.
        internal void Stop()
        {
            stopped = true;
            foreach (var child in Children) child.Stop();
        }

        internal void Clear()
        {
            foreach (var particle in Particles) Recycle(particle);
            Particles.Clear();
            foreach (var child in Children) child.Clear();
        }

        private static void Recycle(Particle particle)
        {
            particle.Bone = null;
            if (spare.Count < 4096) spare.Push(particle);
        }

        internal void Simulate(float dt)
        {
            if (dt <= 0f) return;
            if (Now < 0f)
            {
                Now += dt;
                RememberPoints();
                return;
            }
            if (!started)
            {
                started = true;
                RememberPoints();
                RunOperators(true);
                for (int i = Mathf.Min(Definition.Whole("initial_particles"), Most); i > 0; i--) Make(0f);
            }
            float left = Mathf.Min(dt, maxStep * 10f);
            while (left > 0f)
            {
                float step = Mathf.Min(left, maxStep);
                left -= step;
                if (Step > 0f) LastStep = Step;
                Step = step;
                Now += step;
                RunOperators(true);
                for (int i = 0; i < emitters.Count; i++)
                {
                    float strength = Strength(emitters[i].Op);
                    emitting[i] = !stopped && (strength <= 0f ? emitters[i].Op.GoneOut <= 0f || Now < emitters[i].Op.GoneOut : emitters[i].Emit(strength));
                }
                RunOperators(false);
            }
            foreach (var child in Children) child.Simulate(dt);
            RememberPoints();
        }

        private void RememberPoints()
        {
            for (int i = 0; i <= HighestPoint; i++) Points[i].Was = Points[i].Position;
        }

        private void RunOperators(bool early)
        {
            foreach (var op in operators)
            {
                if (op.Early != early || !early && Particles.Count == 0) continue;
                float strength = Strength(op);
                if (strength <= 0f) continue;
                op.Run(strength);
                Bury();
            }
        }

        private void Bury()
        {
            int keep = 0;
            for (int i = 0; i < Particles.Count; i++)
            {
                if (Particles[i].Dead) Recycle(Particles[i]);
                else Particles[keep++] = Particles[i];
            }
            if (keep < Particles.Count) Particles.RemoveRange(keep, Particles.Count - keep);
        }

        // FadeInOut
        private float Strength(in Operator op)
        {
            float time = op.Period > 0f ? Now / op.Period % 1f : Now;
            if (op.FadeIn > time || op.GoneOut > 0f && op.GoneOut < time) return 0f;
            float full = Mathf.Max(op.FullIn, op.FadeIn), fade = Mathf.Max(op.FadeOut, full), gone = Mathf.Max(op.GoneOut, fade), strength = 1f;
            if (full > time && full > op.FadeIn) strength = Mathf.InverseLerp(op.FadeIn, full, time);
            if (time > fade && gone > fade) strength = Mathf.Min(strength, Mathf.InverseLerp(gone, fade, time));
            return strength;
        }

        private static Operator Timing(Node node, Action<float> run = null, bool early = false) => new()
        {
            Run = run,
            Early = early,
            FadeIn = node.Number("operator start fadein"),
            FullIn = node.Number("operator end fadein"),
            FadeOut = node.Number("operator start fadeout"),
            GoneOut = node.Number("operator end fadeout"),
            Period = node.Number("operator fade oscillate")
        };

        private static int Index(int point) => Mathf.Clamp(point, 0, MostPoints - 1);

        internal Vector3 PointAt(int index, float time)
        {
            ref var point = ref Points[Index(index)];
            return Step <= 0f ? point.Position : Vector3.Lerp(point.Was, point.Position, (time - (Now - Step)) / Step);
        }

        private Vector3 Turn(int index, Vector3 v)
        {
            ref var point = ref Points[Index(index)];
            return point.Forward * v.x + point.Right * v.y + point.Up * v.z;
        }

        private Vector3 Unturn(int index, Vector3 v)
        {
            ref var point = ref Points[Index(index)];
            return new Vector3(Vector3.Dot(v, point.Forward), Vector3.Dot(v, point.Right), Vector3.Dot(v, point.Up));
        }

        private static readonly float[] rolls = MakeRolls();
        private static float[] MakeRolls()
        {
            var random = new System.Random(1998);
            var table = new float[2048];
            for (int i = 0; i < table.Length; i++) table[i] = (float)random.NextDouble();
            return table;
        }

        // same particle, same operator, same answer every frame.
        private float Fixed(Particle particle, int salt) => rolls[((int)particle.Value[Id] + dice + salt) & 2047];
        private float Fixed(Particle particle, int salt, float min, float max, float power) => Lerp(min, max, Power(Fixed(particle, salt), power));
        private static float Power(float value, float power) => power == 1f ? value : Mathf.Pow(value, power);
        private static float Exponential(float min, float max, float power) => Lerp(min, max, Power(Random.value, power));
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static Vector3 Scatter(Vector3 min, Vector3 max) => new(Random.Range(min.x, max.x), Random.Range(min.y, max.y), Random.Range(min.z, max.z));
        private static float Smooth(float t) => t * t * (3f - 2f * t);
        private static float Bias(float t, float bias) => bias is .5f or <= 0f ? t : t / ((1f / bias - 2f) * (1f - t) + 1f);
        private static float Remap(float value, float fromMin, float fromMax, float toMin, float toMax) =>
            fromMin == fromMax ? value >= fromMax ? toMax : toMin : Lerp(toMin, toMax, Mathf.Clamp01((value - fromMin) / (fromMax - fromMin)));

        private static bool ZeroToOne(int field) => field is Alpha or Alpha2;
        private static float Angle(int field) => field is Roll or Yaw or Pitch ? Mathf.Deg2Rad : 1f;

        private static readonly int[] shuffle = MakeShuffle();
        private static int[] MakeShuffle()
        {
            var random = new System.Random(2004);
            var table = new int[256];
            for (int i = 0; i < 256; i++) table[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (table[i], table[j]) = (table[j], table[i]);
            }
            return table;
        }

        // NoiseSIMD: random numbers on a grid, blended in straight lines, -1 to 1.
        internal static float Noise(Vector3 at)
        {
            float fx = Mathf.Floor(at.x), fy = Mathf.Floor(at.y), fz = Mathf.Floor(at.z), x = at.x - fx, y = at.y - fy, z = at.z - fz;
            int ix = (int)((long)fx & 255), iy = (int)((long)fy & 255), iz = (int)((long)fz & 255);
            float near = Lerp(Lerp(Grid(0, 0, 0), Grid(1, 0, 0), x), Lerp(Grid(0, 1, 0), Grid(1, 1, 0), x), y);
            float far = Lerp(Lerp(Grid(0, 0, 1), Grid(1, 0, 1), x), Lerp(Grid(0, 1, 1), Grid(1, 1, 1), x), y);
            return (Lerp(near, far, z) - .5f) * 2f;

            float Grid(int dx, int dy, int dz) =>
                rolls[shuffle[(shuffle[(shuffle[(ix + dx) & 255] + iy + dy) & 255] + iz + dz) & 255]];
        }

        private static readonly Vector3 NoiseY = new(100000.5f, 300000.25f, 9000000.75f), NoiseZ = new(110000.25f, 310000.75f, 9100000.5f);

        private static float NoiseRange(Vector3 at, float min, float max, bool absolute, bool inverted)
        {
            float noise = Noise(at);
            if (absolute) noise = Mathf.Abs(noise);
            if (inverted) noise = 1f - noise;
            float scale = absolute ? 1f : .5f;
            return min + (1f - scale) * (max - min) + scale * (max - min) * noise;
        }

        // CalculatePathValues
        private sealed class Path
        {
            internal int Start, End;
            internal readonly int Control;
            internal readonly float Middle, Bulge;

            internal Path(Node node)
            {
                Start = node.Whole("start control point number");
                End = node.Whole("end control point number");
                Control = node.Whole("bulge control 0=random 1=orientation of start pnt 2=orientation of end point");
                Middle = node.Number("mid point position", .5f);
                Bulge = node.Has("bulge") ? node.Number("bulge") : node.Number("random bulge");
            }

            internal void At(SourceParticleSystem system, float time, out Vector3 start, out Vector3 middle, out Vector3 end)
            {
                start = system.PointAt(Start, time);
                end = system.PointAt(End, time);
                middle = Vector3.Lerp(start, end, Middle);
                if (Bulge == 0f) return;
                if (Control == 0)
                {
                    middle += Scatter(Vector3.one * -Bulge, Vector3.one * Bulge);
                    return;
                }
                Vector3 way = end - start, forward = system.Points[Index(Control == 2 ? End : Start)].Forward;
                float length = way.magnitude;
                if (length > 1e-6f) middle += forward * (Bulge * length * (1f - Mathf.Abs(Vector3.Dot(way / length, forward))));
            }

            internal static Vector3 Curve(Vector3 start, Vector3 middle, Vector3 end, float t) =>
                Vector3.LerpUnclamped(Vector3.LerpUnclamped(start, middle, t), Vector3.LerpUnclamped(middle, end, t), t);
        }

        private void Make(float when)
        {
            if (Particles.Count >= Most) return;
            var particle = spare.Count > 0 ? spare.Pop() : new Particle();
            Array.Clear(particle.Value, 0, Fields);
            particle.Dead = false;
            particle.Position = particle.Previous = Vector3.zero;
            var value = particle.Value;
            var color = Definition.Tint("color", Vector4.one);
            particle.Color = color;
            value[Life] = 1f;
            value[Radius] = Definition.Number("radius", 5f);
            value[Roll] = Definition.Number("rotation") * Mathf.Deg2Rad;
            value[RollSpeed] = Definition.Number("rotation_speed") * Mathf.Deg2Rad;
            value[Alpha] = color.w;
            value[Alpha2] = 1f;
            value[Born] = when;
            value[Sequence] = Definition.Number("sequence_number");
            value[SequenceTwo] = Definition.Number("sequence_number 1");
            value[Trail] = .1f;
            value[Id] = born++ & 0xffff;
            int written = 1 << Born;
            foreach (var starter in starters)
            {
                if (starter.Late || (starter.Writes & ~written) == 0) continue;
                starter.Run(particle);
                written |= starter.Writes;
            }
            foreach (var starter in starters) if (starter.Late) starter.Run(particle);
            Array.Copy(value, particle.First, Fields);
            particle.FirstColor = particle.Color;
            Particles.Add(particle);
        }

        private void AddEmitter(Node node)
        {
            Func<float, bool> emit;
            float start = node.Number("emission_start_time");
            switch (node.Function)
            {
                case "emit_instantaneously":
                {
                    float latest = node.Number("emission_start_time max", -1f);
                    if (latest > start) start = Random.Range(start, latest);
                    int least = node.Whole("num_to_emit_minimum", -1), left = node.Whole("num_to_emit", 100), each = node.Whole("maximum emission per frame", -1);
                    if (least >= 0) left = Random.Range(Mathf.Min(least, left), left + 1);
                    int scale = node.Whole("emission count scale control point", -1), field = Mathf.Clamp(node.Whole("emission count scale control point field"), 0, 2);
                    bool scaled = scale < 0;
                    emit = _ =>
                    {
                        if (Now < start) return true;
                        if (!scaled)
                        {
                            scaled = true;
                            left = Mathf.RoundToInt(left * Points[Index(scale)].Position[field]);
                        }
                        int count = Mathf.Min(left, each > 0 ? each : Most);
                        for (int i = 0; i < count; i++) Make(start);
                        left -= count;
                        return left > 0;
                    };
                    break;
                }
                case "emit_continuously":
                {
                    float rate = node.Number("emission_rate", 100f), length = node.Number("emission_duration"), used = node.Number("scale emission to used control points"), owed = 0f;
                    emit = strength =>
                    {
                        float from = Mathf.Max(Now - Step, start), to = length > 0f ? Mathf.Min(Now, start + length) : Now;
                        if (Now < start) return true;
                        if (to <= from) return length <= 0f;
                        owed += rate * strength * (used > 0f ? used * HighestPoint : 1f) * (to - from);
                        int count = Mathf.Min((int)owed, 10000);
                        owed -= count;
                        for (int i = 0; i < count && Particles.Count < Most; i++) Make(Lerp(from, to, (i + 1f) / count));
                        return length <= 0f || Now < start + length;
                    };
                    break;
                }
                default:
                    Unknown(node);
                    return;
            }
            emitters.Add((Timing(node), emit));
            emitting.Add(true);
        }

        private static readonly HashSet<string> strangers = new();
        private static void Unknown(Node node)
        {
            if (strangers.Add(node.Text("functionName"))) Log.Chatty($"[Source] particles want {node.Text("functionName")} and i have no idea how to do that.");
        }

        private void Start(int writes, bool late, Action<Particle> run) => starters.Add(new Starter { Run = run, Writes = writes, Late = late });

        private void Range(Node node, int field, string min, string max, string power, float fallback, float scale)
        {
            float low = node.Number(min, fallback) * scale, high = node.Number(max, fallback) * scale, exponent = node.Number(power, 1f);
            Start(1 << field, false, p => p.Value[field] = Exponential(low, high, exponent));
        }

        private void AddStarter(Node node)
        {
            const int Placed = 1 | 1 << 2;
            int point = node.Whole("control point number", node.Whole("control_point_number"));
            switch (node.Function)
            {
                case "alpha random": Range(node, Alpha, "alpha_min", "alpha_max", "alpha_random_exponent", 255f, 1f / 255f); break;
                case "lifetime random": Range(node, Life, "lifetime_min", "lifetime_max", "lifetime_random_exponent", 0f, 1f); break;
                case "radius random": Range(node, Radius, "radius_min", "radius_max", "radius_random_exponent", 1f, 1f); break;
                case "trail length random": Range(node, Trail, "length_min", "length_max", "length_random_exponent", .1f, 1f); break;
                case "sequence random":
                case "sequence two random":
                {
                    int min = node.Whole("sequence_min"), max = Mathf.Max(min, node.Whole("sequence_max")), field = node.Text("functionName").Contains("Two") ? SequenceTwo : Sequence;
                    Start(1 << field, false, p => p.Value[field] = Random.Range(min, max + 1));
                    break;
                }
                case "rotation random":
                case "rotation yaw random":
                {
                    bool roll = node.Has("rotation_initial") || node.Text("functionName") == "Rotation Random";
                    string name = roll ? "rotation" : "yaw";
                    float at = node.Number(name + "_initial") * Mathf.Deg2Rad, min = node.Number(name + "_offset_min") * Mathf.Deg2Rad,
                        max = node.Number(name + "_offset_max", 360f) * Mathf.Deg2Rad, power = node.Number(name + "_random_exponent", 1f);
                    bool flip = node.Flag("randomly_flip_direction", roll);
                    int field = roll ? Roll : Yaw;
                    Start(1 << field, false, p => p.Value[field] = (at + Exponential(min, max, power)) * (flip && Random.value < .5f ? -1f : 1f));
                    break;
                }
                case "rotation yaw flip random":
                {
                    float chance = node.Number("Flip Percentage", .5f);
                    Start(1 << Yaw, true, p =>
                    {
                        if (Random.value < chance) p.Value[Yaw] = Mathf.PI + p.Value[Yaw] % Mathf.PI;
                    });
                    break;
                }
                case "color random":
                {
                    Vector3 one = node.Tint("color1", Vector4.one), two = node.Tint("color2", Vector4.one), low = node.Tint("tint clamp min", Vector4.zero), high = node.Tint("tint clamp max", Vector4.one);
                    float tint = node.Number("tint_perc");
                    int at = node.Whole("tint control point");
                    Start(1 << Tint, false, p =>
                    {
                        p.Color = Vector3.Lerp(one, two, Random.value);
                        if (tint == 0f) return;
                        Vector3 light = LightAt(Points[Index(at)].Position);
                        p.Color = Vector3.Lerp(p.Color, Vector3.Min(Vector3.Max(light, low), high), tint);
                    });
                    break;
                }
                case "position within sphere random":
                {
                    float near = node.Number("distance_min"), far = node.Number("distance_max"), slow = node.Number("speed_min"), fast = node.Number("speed_max"), power = node.Number("speed_random_exponent", 1f);
                    Vector3 bias = node.Vector("distance_bias", Vector3.one), positive = node.Vector("distance_bias_absolute_value"),
                        push = node.Vector("speed_in_local_coordinate_system_min"), shove = node.Vector("speed_in_local_coordinate_system_max");
                    bool local = node.Flag("bias in local system") && bias != Vector3.one, spread = node.Flag("randomly distribute to highest supplied Control Point");
                    float growth = node.Number("randomly distribution growth time");
                    int scale = node.Whole("scale cp (distance/speed/local speed)", -1);
                    Start(Placed, false, p =>
                    {
                        float time = Mathf.Max(p.Value[Born], Now - Step);
                        int at = point;
                        if (spread) at = Random.Range(point, Mathf.Max(point, Mathf.FloorToInt(HighestPoint * (growth > 0f ? Mathf.Min(Now, growth) / growth : 1f))) + 1);
                        Vector3 scales = scale >= 0 ? Points[Index(scale)].Position : Vector3.one, way = Random.insideUnitSphere;
                        float length = way.magnitude;
                        if (positive.x != 0f) way.x = Mathf.Abs(way.x);
                        if (positive.y != 0f) way.y = Mathf.Abs(way.y);
                        if (positive.z != 0f) way.z = Mathf.Abs(way.z);
                        way = Vector3.Scale(way, bias).normalized;
                        Vector3 offset = way * (Lerp(near, far, length) * scales.x);
                        p.Position = PointAt(at, time) + (local ? Turn(at, offset) : offset);
                        Vector3 speed = fast > 0f ? way * (Exponential(slow, fast, power) * scales.y) : Vector3.zero;
                        speed += Turn(at, Scatter(push, shove)) * scales.z;
                        p.Previous = p.Position - speed * LastStep;
                    });
                    break;
                }
                case "position within box random":
                {
                    Vector3 min = node.Vector("min"), max = node.Vector("max");
                    bool local = node.Flag("use local space");
                    Start(Placed, false, p =>
                    {
                        Vector3 offset = Scatter(min, max);
                        p.Position = p.Previous = PointAt(point, p.Value[Born]) + (local ? Turn(point, offset) : offset);
                    });
                    break;
                }
                case "position on model random":
                    Start(Placed, false, p => OnModel(p, point));
                    break;
                case "position along path random":
                {
                    var path = new Path(node);
                    float loose = node.Number("maximum distance");
                    Start(Placed, false, p =>
                    {
                        path.At(this, p.Value[Born], out var a, out var b, out var c);
                        p.Position = p.Previous = Path.Curve(a, b, c, Random.value) + Scatter(Vector3.one * -loose, Vector3.one * loose);
                    });
                    break;
                }
                case "position along path sequential":
                {
                    var path = new Path(node);
                    float loose = node.Number("maximum distance"), t = 0f, step = 1f / Mathf.Max(1f, node.Number("particles to map from start to end", 100f) - 1f);
                    bool loop = node.Flag("restart behavior (0 = bounce, 1 = loop )", true), pairs = node.Flag("Use sequential CP pairs between start and end point");
                    int first = path.Start, last = Mathf.Max(first + 1, path.End), pair = first;
                    Start(Placed, false, p =>
                    {
                        if (pairs)
                        {
                            path.Start = pair;
                            path.End = pair + 1;
                        }
                        if (t > 1f + 1e-6f || t < 0f)
                        {
                            if (loop) t -= 1f + Mathf.Abs(step);
                            else
                            {
                                step = -step;
                                t += 2f * step;
                            }
                            t = Mathf.Clamp01(t);
                        }
                        path.At(this, p.Value[Born], out var a, out var b, out var c);
                        p.Position = p.Previous = Path.Curve(a, b, c, t) + Scatter(Vector3.one * -loose, Vector3.one * loose);
                        t += step;
                        if (pairs && ++pair >= last) pair = first;
                    });
                    break;
                }
                case "position modify offset random":
                {
                    Vector3 min = node.Vector("offset min"), max = node.Vector("offset max");
                    bool local = node.Flag("offset in local space 0/1"), sized = node.Flag("offset proportional to radius 0/1");
                    Start(Placed, true, p =>
                    {
                        Vector3 offset = Scatter(min, max) * (sized ? p.Value[Radius] : 1f);
                        if (local) offset = Turn(point, offset);
                        p.Position += offset;
                        p.Previous += offset;
                    });
                    break;
                }
                case "position modify warp random":
                {
                    Vector3 min = node.Vector("warp min", Vector3.one), max = node.Vector("warp max", Vector3.one);
                    if (node.Flag("reverse warp (0/1)")) (min, max) = (max, min);
                    float begin = node.Number("warp transition start time"), length = node.Number("warp transition time (treats min/max as start/end sizes)");
                    bool counting = node.Flag("use particle count instead of time");
                    int counted = 0;
                    Start(Placed, true, p =>
                    {
                        Vector3 warp = length != 0f ? Vector3.Lerp(min, max, ((counting ? counted++ : p.Value[Born]) - begin) / length) : Scatter(min, max), at = PointAt(point, p.Value[Born]);
                        p.Position = at + Turn(point, Vector3.Scale(Unturn(point, p.Position - at), warp));
                        p.Previous = at + Turn(point, Vector3.Scale(Unturn(point, p.Previous - at), warp));
                    });
                    break;
                }
                case "remap noise to scalar":
                {
                    int field = Mathf.Clamp(node.Whole("output field", Radius), 0, Fields - 1);
                    float time = node.Number("time noise coordinate scale", .1f), space = node.Number("spatial noise coordinate scale", .001f), later = node.Number("time coordinate offset"),
                        clock = node.Number("world time noise coordinate scale"), min = node.Number("output minimum") * Angle(field), max = node.Number("output maximum", 1f) * Angle(field);
                    Vector3 off = node.Vector("spatial coordinate offset");
                    bool absolute = node.Flag("absolute value"), inverted = node.Flag("invert absolute value");
                    Start(1 << field, false, p =>
                    {
                        float beat = (p.Value[Born] + later) * time + Time.time * 1000f * clock;
                        float made = NoiseRange(Vector3.one * beat + (p.Position + off) * space, min, max, absolute, inverted);
                        p.Value[field] = ZeroToOne(field) ? Mathf.Clamp01(made) : made;
                    });
                    break;
                }
                case "velocity noise":
                {
                    float time = node.Number("Time Noise Coordinate Scale", 1f), space = node.Number("Spatial Noise Coordinate Scale", .01f), later = node.Number("Time Coordinate Offset");
                    Vector3 off = node.Vector("Spatial Coordinate Offset"), absolute = node.Vector("Absolute Value"), inverted = node.Vector("Invert Abs Value"),
                        min = node.Vector("output minimum"), max = node.Vector("output maximum", Vector3.one);
                    bool local = node.Flag("Apply Velocity in Local Space (0/1)");
                    Start(1 << 2, true, p =>
                    {
                        Vector3 at = Vector3.one * ((p.Value[Born] + later) * time) + (p.Position + off) * space;
                        Vector3 speed = new(NoiseRange(at, min.x, max.x, absolute.x != 0f, inverted.x != 0f), NoiseRange(at + NoiseY, min.y, max.y, absolute.y != 0f, inverted.y != 0f),
                            NoiseRange(at + NoiseZ, min.z, max.z, absolute.z != 0f, inverted.z != 0f));
                        speed *= LastStep;
                        p.Previous -= local ? Turn(point, speed) : speed;
                    });
                    break;
                }
                case "velocity inherit from control point":
                {
                    float scale = node.Number("velocity scale", 1f);
                    Start(1 << 2, true, p =>
                    {
                        if (Step > 0f) p.Previous -= (Points[Index(point)].Position - Points[Index(point)].Was) / Step * (scale * LastStep);
                    });
                    break;
                }
                case "lifetime pre-age noise":
                {
                    float time = node.Number("time noise coordinate scale", 1f), space = node.Number("spatial noise coordinate scale", 1f), later = node.Number("time coordinate offset"),
                        min = node.Number("start age minimum"), max = node.Number("start age maximum", 1f);
                    Vector3 off = node.Vector("spatial coordinate offset");
                    bool absolute = node.Flag("absolute value"), inverted = node.Flag("invert absolute value");
                    Start(1 << Born, true, p => p.Value[Born] -= p.Value[Life] *
                        Mathf.Clamp01(NoiseRange(Vector3.one * ((p.Value[Born] + later) * time) + (p.Position + off) * space, min, max, absolute, inverted)));
                    break;
                }
                case "lifetime from sequence":
                {
                    float rate = node.Number("Frames Per Second", 30f);
                    Start(1 << Life, true, p =>
                    {
                        if (rate == 0f || Sheet == null) return;
                        float span = Sheet.At(p.Value[Sequence]).Span;
                        p.Value[Life] = span > 0f ? span / rate : 1f;
                    });
                    break;
                }
                case "remap initial scalar":
                {
                    int from = Mathf.Clamp(node.Whole("input field", Born), 0, Fields - 1), field = Mathf.Clamp(node.Whole("output field", Radius), 0, Fields - 1);
                    var when = new Window(node);
                    float low = node.Number("input minimum"), high = node.Number("input maximum", 1f), min = node.Number("output minimum"), max = node.Number("output maximum", 1f);
                    bool scale = node.Flag("output is scalar of initial random range"), inside = node.Flag("only active within specified input range");
                    Start(1 << field, true, p =>
                    {
                        float value = p.Value[from];
                        if (when.Closed(p.Value[Born]) || inside && (value < low || value > high)) return;
                        float made = Remap(value, low, high, min, max);
                        p.Value[field] = scale ? made * p.Value[field] : made;
                    });
                    break;
                }
                case "remap scalar to vector":
                {
                    int from = Mathf.Clamp(node.Whole("input field", Born), 0, Fields - 1), field = node.Whole("output field");
                    var when = new Window(node);
                    float low = node.Number("input minimum"), high = node.Number("input maximum", 1f);
                    Vector3 min = node.Vector("output minimum"), max = node.Vector("output maximum", Vector3.one);
                    bool scale = node.Flag("output is scalar of initial random range"), local = node.Flag("use local system", true);
                    Start(field == 0 ? Placed : 1 << Tint, true, p =>
                    {
                        if (when.Closed(p.Value[Born])) return;
                        float value = p.Value[from];
                        Vector3 made = new(Remap(value, low, high, min.x, max.x), Remap(value, low, high, min.y, max.y), Remap(value, low, high, min.z, max.z));
                        if (field == 0) p.Position = p.Previous = PointAt(point, p.Value[Born]) + (local ? Turn(point, made) : made);
                        else if (field == Tint) p.Color = scale ? Vector3.Scale(p.Color, made) : made;
                    });
                    break;
                }
                default: Unknown(node); break;
            }
        }

        private readonly struct Window
        {
            private readonly float start, end;

            internal Window(Node node)
            {
                start = node.Number("emitter lifetime start time (seconds)", -1f);
                end = node.Number("emitter lifetime end time (seconds)", -1f);
            }

            internal bool Closed(float time) => start != -1f && end != -1f && (time < start || time >= end);
        }

        internal SourceSheet Sheet;

        private Transform bodyOwner;
        private Collider[] body;

        // a control point hanging off something with a body picks one of its colliders. without one it's just the point.
        private void OnModel(Particle p, int index)
        {
            var model = Points[Index(index)].Model;
            p.Position = p.Previous = PointAt(index, p.Value[Born]);
            if (!model) return;
            if (model != bodyOwner)
            {
                bodyOwner = model;
                // ClosestPoint can't do hollow meshes, and a detection trigger the size of a room isn't a body part.
                body = Array.FindAll(model.GetComponentsInChildren<Collider>(), item => !item.isTrigger && item is not (MeshCollider { convex: false } or TerrainCollider or WheelCollider));
            }
            if (body.Length == 0) return;
            var part = body[Random.Range(0, body.Length)];
            if (!part) return;
            var box = part.bounds;
            Vector3 world = part.ClosestPoint(Scatter(box.min, box.max));
            p.Bone = part.transform;
            p.OnBone = p.Bone.InverseTransformPoint(world);
            p.BoneWas = p.Position = p.Previous = FromWorld(world);
        }

        internal static Vector3 FromWorld(Vector3 world) => SourceBsp.Direction(world) / SourceBsp.Units;

        private Vector3 LightAt(Vector3 source)
        {
            if (bsp == null) return Vector3.one;
            Span<Color> sides = stackalloc Color[6];
            if (!bsp.SampleAmbient(SourceBsp.World(source), sides)) return Vector3.one;
            Vector3 light = Vector3.zero;
            foreach (var side in sides) light += new Vector3(side.r, side.g, side.b) / 6f;
            return Vector3.Min(light, Vector3.one);
        }

        private float Age(Particle p) => Now - p.Value[Born];

        private void Each(Node node, Action<Particle, float> run) => operators.Add(Timing(node, strength =>
        {
            foreach (var particle in Particles) run(particle, strength);
        }));

        private void AddOperator(Node node, int salt)
        {
            int point = node.Whole("control point number");
            switch (node.Function)
            {
                case "movement basic":
                {
                    Vector3 gravity = node.Vector("gravity");
                    float drag = Mathf.Max(0f, node.Number("drag"));
                    int passes = node.Whole("max constraint passes", 3);
                    operators.Add(Timing(node, _ => Move(gravity, drag, passes)));
                    break;
                }
                case "lifespan decay":
                    Each(node, (p, _) => p.Dead |= p.Value[Life] <= 0f || Age(p) >= p.Value[Life]);
                    break;
                case "alpha fade and decay":
                {
                    float startAlpha = node.Number("start_alpha", 1f), endAlpha = node.Number("end_alpha"), inStart = node.Number("start_fade_in_time"), inEnd = node.Number("end_fade_in_time", .5f),
                        outStart = node.Number("start_fade_out_time", .5f), outEnd = node.Number("end_fade_out_time", 1f);
                    Each(node, (p, _) =>
                    {
                        float age = Age(p), life = p.Value[Life], full = p.First[Alpha];
                        if (age >= life)
                        {
                            p.Dead = true;
                            return;
                        }
                        age /= life;
                        if (inStart <= age && inEnd > age) p.Value[Alpha] = Lerp(full * startAlpha, full, Smooth((age - inStart) / (inEnd - inStart)));
                        if (outStart <= age && outEnd > age) p.Value[Alpha] = Lerp(full, full * endAlpha, Smooth((age - outStart) / (outEnd - outStart)));
                    });
                    break;
                }
                case "alpha fade in random":
                {
                    float min = node.Number("fade in time min", .25f), max = node.Number("fade in time max", .25f), power = node.Number("fade in time exponent", 1f);
                    bool share = node.Flag("proportional 0/1", true);
                    Each(node, (p, _) =>
                    {
                        float fade = Fixed(p, salt, min, max, power), age = share ? Mathf.Clamp01(Age(p) / Mathf.Max(1e-6f, p.Value[Life])) : Age(p);
                        if (fade > age) p.Value[Alpha] = p.First[Alpha] * Smooth(Mathf.Clamp01(age / fade));
                    });
                    break;
                }
                case "alpha fade out random":
                {
                    float min = node.Number("fade out time min", .25f), max = node.Number("fade out time max", .25f), power = node.Number("fade out time exponent", 1f), bias = node.Number("fade bias", .5f);
                    bool share = node.Flag("proportional 0/1", true), ease = node.Flag("ease in and out", true);
                    Each(node, (p, _) =>
                    {
                        float fade = Fixed(p, salt, min, max, power), life = share ? 1f : p.Value[Life], age = share ? Age(p) / Mathf.Max(1e-6f, p.Value[Life]) : Age(p), from = life - fade;
                        if (from >= age) return;
                        float t = fade > 0f ? Mathf.Clamp01((age - from) / fade) : 1f;
                        p.Value[Alpha] = p.First[Alpha] * (1f - (ease ? Smooth(t) : Bias(t, bias)));
                    });
                    break;
                }
                case "color fade":
                {
                    Vector3 goal = node.Tint("color_fade", Vector4.one);
                    float start = node.Number("fade_start_time"), end = node.Number("fade_end_time", 1f);
                    bool ease = node.Flag("ease_in_and_out", true);
                    if (end == start) break;
                    Each(node, (p, _) =>
                    {
                        if (p.Value[Life] <= 0f) return;
                        float t = Mathf.Clamp01((Age(p) / p.Value[Life] - start) / (end - start));
                        p.Color = Vector3.Lerp(p.FirstColor, goal, ease ? Smooth(t) : t);
                    });
                    break;
                }
                case "radius scale":
                {
                    float start = node.Number("start_time"), end = node.Number("end_time", 1f), from = node.Number("radius_start_scale", 1f), to = node.Number("radius_end_scale", 1f), bias = node.Number("scale_bias", .5f);
                    bool ease = node.Flag("ease_in_and_out");
                    if (end <= start) break;
                    Each(node, (p, _) =>
                    {
                        float age = p.Value[Life] > 0f ? Age(p) / p.Value[Life] : -1f;
                        if (age < start || age >= end) return;
                        age = (age - start) / (end - start);
                        p.Value[Radius] = p.First[Radius] * Lerp(from, to, ease ? Smooth(age) : Bias(age, bias));
                    });
                    break;
                }
                case "rotation spin roll":
                case "rotation spin yaw":
                {
                    bool roll = node.Function == "rotation spin roll";
                    string name = roll ? "spin" : "yaw";
                    float rate = node.Number(name + "_rate_degrees") * Mathf.Deg2Rad, stop = node.Number(name + "_stop_time"), slowest = Mathf.Abs(node.Number(name + "_rate_min") * Mathf.Deg2Rad) * Tau;
                    int field = roll ? Roll : Yaw;
                    Each(node, (p, strength) =>
                    {
                        if (rate == 0f) return;
                        // yes, valve multiplies radians by two pi again. the effects were tuned with it.
                        float turn = Step * rate * strength * Tau;
                        if (stop != 0f) turn *= Mathf.Max(0f, 1f - Age(p) / Mathf.Max(1e-6f, p.Value[Life] * stop));
                        p.Value[field] = (p.Value[field] + (turn <= Step * slowest ? Step * slowest : turn)) % Tau;
                    });
                    break;
                }
                case "rotation basic":
                    Each(node, (p, strength) => p.Value[Roll] += Mathf.Min(Step, Age(p)) * strength * p.Value[RollSpeed]);
                    break;
                case "oscillate scalar": Oscillate(node, salt, false); break;
                case "oscillate vector": Oscillate(node, salt, true); break;
                case "noise scalar":
                {
                    int field = Mathf.Clamp(node.Whole("output field", Radius), 0, Fields - 1);
                    float scale = node.Number("noise coordinate scale", .1f), min = node.Number("output minimum") * Angle(field), max = node.Number("output maximum", 1f) * Angle(field);
                    bool add = node.Flag("additive");
                    Each(node, (p, _) =>
                    {
                        float made = NoiseRange(p.Position * scale, min, max, false, false);
                        p.Value[field] = add ? p.Value[field] + made * Step : made;
                    });
                    break;
                }
                case "noise vector":
                {
                    int field = node.Whole("output field", Tint);
                    float scale = node.Number("noise coordinate scale", .1f);
                    Vector3 min = node.Vector("output minimum"), max = node.Vector("output maximum", Vector3.one);
                    bool add = node.Flag("additive");
                    Each(node, (p, _) =>
                    {
                        Vector3 at = p.Position * scale, made = new(NoiseRange(at, min.x, max.x, false, false), NoiseRange(at + NoiseY, min.y, max.y, false, false), NoiseRange(at + NoiseY + NoiseZ, min.z, max.z, false, false));
                        if (field == Tint) p.Color = add ? p.Color + made * Step : made;
                        else if (field == 0) p.Position = add ? p.Position + made * Step : made;
                    });
                    break;
                }
                case "remap scalar":
                {
                    int from = Mathf.Clamp(node.Whole("input field", Alpha), 0, Fields - 1), field = Mathf.Clamp(node.Whole("output field", Radius), 0, Fields - 1);
                    float low = node.Number("input minimum"), high = node.Number("input maximum", 1f), min = node.Number("output minimum"), max = node.Number("output maximum", 1f);
                    Each(node, (p, strength) => p.Value[field] = Lerp(p.Value[field], Remap(p.Value[from], low, high, min, max), strength));
                    break;
                }
                case "remap distance to control point to scalar":
                {
                    int field = Mathf.Clamp(node.Whole("output field", Radius), 0, Fields - 1), at = node.Whole("control point");
                    float low = node.Number("distance minimum"), high = node.Number("distance maximum", 128f), min = node.Number("output minimum"), max = node.Number("output maximum", 1f),
                        reach = node.Number("Maximum Trace Length", -1f), sight = node.Number("LOS Failure Scalar");
                    bool first = node.Flag("output is scalar of initial random range"), current = node.Flag("output is scalar of current value"), inside = node.Flag("only active within specified distance"), los = node.Flag("ensure line of sight");
                    if (ZeroToOne(field))
                    {
                        min = Mathf.Clamp01(min);
                        max = Mathf.Clamp01(max);
                    }
                    Each(node, (p, strength) =>
                    {
                        Vector3 center = Points[Index(at)].Position, way = p.Position - center;
                        float distance = way.magnitude;
                        if (inside && (distance < low || distance > high)) return;
                        if (los && Physics.Raycast(SourceBsp.World(center), SourceBsp.Direction(way), out var hit, (reach > 0f ? Mathf.Min(reach, distance) : distance) * SourceBsp.Units, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            distance = hit.distance / SourceBsp.Units * sight;
                        float made = Remap(distance, low, high, min, max) * (first ? p.First[field] : 1f) * (current ? p.Value[field] : 1f);
                        p.Value[field] = Lerp(p.Value[field], made, strength);
                    });
                    break;
                }
                case "movement lock to control point":
                {
                    float startMin = node.Number("start_fadeout_min", 1f), startMax = node.Number("start_fadeout_max", 1f), startPower = node.Number("start_fadeout_exponent", 1f),
                        endMin = node.Number("end_fadeout_min", 1f), endMax = node.Number("end_fadeout_max", 1f), endPower = node.Number("end_fadeout_exponent", 1f), range = node.Number("distance fade range");
                    bool turning = node.Flag("lock rotation"), aimed = false;
                    Quaternion was = Quaternion.identity;
                    operators.Add(Timing(node, strength =>
                    {
                        ref var center = ref Points[Index(point)];
                        Quaternion facing = turning ? Quaternion.LookRotation(center.Forward, center.Up) : Quaternion.identity, turned = aimed ? facing * Quaternion.Inverse(was) : Quaternion.identity;
                        aimed = true;
                        was = facing;
                        Vector3 now = center.Position, before = center.Was;
                        foreach (var p in Particles)
                        {
                            Vector3 from = Age(p) <= Step ? PointAt(point, p.Value[Born]) : before, delta = (now - from) * strength;
                            float life = p.Value[Life], age = life > 0f ? Mathf.Clamp01(Age(p) / life) : 0f;
                            float fade = Fixed(p, salt + 9, startMin, startMax, startPower), gone = Fixed(p, salt + 10, endMin, endMax, endPower);
                            float hold = gone <= fade ? age >= gone && gone < 1f ? 0f : 1f : 1f - Smooth(Mathf.Clamp01((age - fade) / (gone - fade)));
                            if (range != 0f) hold *= Mathf.Pow(1f - Smooth(Mathf.Clamp01((p.Position + delta * hold - now).magnitude / range)), 2.3219f);
                            if (turning)
                            {
                                Quaternion part = Quaternion.Slerp(Quaternion.identity, turned, hold * strength);
                                p.Position = from + part * (p.Position - from);
                                p.Previous = from + part * (p.Previous - from);
                            }
                            p.Position += delta * hold;
                            p.Previous += delta * hold;
                        }
                    }));
                    break;
                }
                case "movement lock to bone":
                {
                    float start = node.Number("lifetime fade start"), end = node.Number("lifetime fade end");
                    Each(node, (p, strength) =>
                    {
                        if (!p.Bone) return;
                        Vector3 now = FromWorld(p.Bone.TransformPoint(p.OnBone)), delta = (now - p.BoneWas) * Mathf.Clamp01(Age(p) / Step);
                        p.BoneWas = now;
                        float age = Age(p);
                        if (end > 0f && age >= end) return;
                        if (age > start) delta *= strength * (end > start ? 1f - (age - start) / (end - start) : 1f);
                        p.Position += delta;
                        p.Previous += delta;
                    });
                    break;
                }
                case "movement dampen relative to control point":
                {
                    float range = node.Number("falloff range", 100f), scale = node.Number("dampen scale", 1f);
                    if (range <= 0f) break;
                    Each(node, (p, strength) =>
                    {
                        float distance = (p.Position - Points[Index(point)].Position).magnitude;
                        if (distance > range) return;
                        p.Position = Vector3.Lerp(p.Position, p.Previous + (p.Position - p.Previous) * Mathf.Pow(distance / range, scale), strength);
                    });
                    break;
                }
                case "cull random":
                {
                    float start = node.Number("Cull Start Time"), end = node.Number("Cull End Time", 1f), power = node.Number("Cull Time Exponent", 1f), share = node.Number("Cull Percentage", .5f);
                    Each(node, (p, strength) =>
                    {
                        if (Random.value > share * strength) return;
                        float age = Mathf.Clamp01(Age(p) / Mathf.Max(1e-6f, p.Value[Life]));
                        if (age >= start && age <= end && age >= Exponential(start, end, power)) p.Dead = true;
                    });
                    break;
                }
                case "cull when crossing plane":
                {
                    int at = node.Whole("Control Point for point on plane");
                    float off = node.Number("Cull plane offset");
                    Vector3 normal = node.Vector("Plane Normal", Vector3.forward).normalized;
                    Each(node, (p, _) => p.Dead |= Vector3.Dot(p.Position - Points[Index(at)].Position, normal) < off);
                    break;
                }
                case "set control point positions":
                {
                    int head = node.Whole("Control Point to offset positions from");
                    bool world = node.Flag("Set positions in world space");
                    var spots = new List<(int Point, Vector3 At)>();
                    string[] ranks = { "First", "Second", "Third", "Fourth" };
                    for (int i = 0; i < ranks.Length; i++)
                        spots.Add((node.Whole(ranks[i] + " Control Point Number", i + 1), node.Vector(ranks[i] + " Control Point Location", i switch { 0 => new Vector3(128f, 0f), 1 => new Vector3(0f, 128f), 2 => new Vector3(-128f, 0f), _ => new Vector3(0f, -128f) })));
                    operators.Add(Timing(node, _ =>
                    {
                        foreach (var (target, at) in spots) MovePoint(target, world ? at : Points[Index(head)].Position + Turn(head, at));
                    }, true));
                    break;
                }
                case "set child control points from particle positions":
                {
                    int target = node.Whole("Group ID to affect"), first = node.Whole("First control point to set"), count = node.Whole("# of control points to set", 1), from = node.Whole("first particle to copy");
                    bool aim = node.Flag("Set orientation");
                    operators.Add(Timing(node, _ =>
                    {
                        for (int i = 0; i < count && from + i < Particles.Count; i++)
                        {
                            if (first + i < 0 || from + i < 0) continue;
                            var p = Particles[from + i];
                            Vector3 forward = (p.Position - p.Previous).normalized;
                            foreach (var child in Children)
                            {
                                if (child.group != target) continue;
                                if (aim && forward != Vector3.zero)
                                {
                                    Vector3 right = Vector3.Cross(forward, Mathf.Abs(forward.z) > .99f ? Vector3.right : Vector3.forward).normalized;
                                    child.SetPoint(first + i, p.Position, forward, right, Vector3.Cross(right, forward));
                                }
                                else child.MovePoint(first + i, p.Position);
                            }
                        }
                    }));
                    break;
                }
                case "color light from control point":
                case "controlpoint light": Lit(node); break;
                default: Unknown(node); break;
            }
        }

        private void Oscillate(Node node, int salt, bool vector)
        {
            int field = Mathf.Clamp(node.Whole("oscillation field", vector ? 0 : Alpha), 0, Fields - 1);
            bool share = node.Flag("proportional 0/1", true), window = node.Flag("start/end proportional", true);
            float startMin = node.Number("start time min"), startMax = node.Number("start time max"), endMin = node.Number("end time min", 1f), endMax = node.Number("end time max", 1f),
                times = node.Number("oscillation multiplier", 2f), phase = node.Number("oscillation start phase", .5f);
            Vector3 rateMin, rateMax, waveMin, waveMax;
            if (vector)
            {
                rateMin = node.Vector("oscillation rate min");
                rateMax = node.Vector("oscillation rate max");
                waveMin = node.Vector("oscillation frequency min", Vector3.one);
                waveMax = node.Vector("oscillation frequency max", Vector3.one);
            }
            else
            {
                rateMin = Vector3.one * node.Number("oscillation rate min");
                rateMax = Vector3.one * node.Number("oscillation rate max");
                waveMin = Vector3.one * node.Number("oscillation frequency min", 1f);
                waveMax = Vector3.one * node.Number("oscillation frequency max", 1f);
            }
            Each(node, (p, strength) =>
            {
                float life = p.Value[Life];
                if (life <= 0f) return;
                float age = window ? Age(p) / life : Age(p);
                if (age < Lerp(startMin, startMax, Fixed(p, salt + 11)) || age >= Lerp(endMin, endMax, Fixed(p, salt + 12))) return;
                if (!vector)
                {
                    float value = p.Value[field] + Swing(0, salt + 1, salt);
                    p.Value[field] = ZeroToOne(field) ? Mathf.Clamp01(value) : value;
                    return;
                }
                Vector3 push = new(Swing(0, salt + 3, salt + 8), Swing(1, salt + 7, salt + 12), Swing(2, salt + 9, salt + 15));
                if (field == Tint)
                {
                    p.Color += push;
                    for (int i = 0; i < 3; i++) p.Color[i] = Mathf.Clamp01(p.Color[i]);
                }
                else if (field == 0) p.Position += push;

                float Swing(int axis, int rateSalt, int waveSalt)
                {
                    float rate = Lerp(rateMin[axis], rateMax[axis], Fixed(p, rateSalt)), wave = Lerp(waveMin[axis], waveMax[axis], Fixed(p, waveSalt));
                    float at = share ? times * (Age(p) / life) * wave + phase : (times * Now + phase) * wave;
                    return rate * strength * Step * Mathf.Sin(at * Mathf.PI);
                }
            });
        }

        // C_OP_ControlpointLight. four imaginary lamps that only shine on particles.
        private void Lit(Node node)
        {
            var lamps = new List<(int Point, Vector3 Offset, Vector3 Color, bool Spot, bool Map, Vector3 Way, float K0, float K1, float K2, float End, float Inner, float Outer)>();
            for (int i = 1; i <= 4; i++)
            {
                string name = $"Light {i} ";
                Vector3 color = node.Tint(name + "Color", Vector4.zero);
                bool map = node.Flag(name + "Dynamic Light");
                if (color == Vector3.zero && !map) continue;
                // SetupNewStyleAttenuation: one over a parabola that is 1 at the lamp, 2 at the 50% distance and 256 at the 0% one.
                float half = Mathf.Max(1e-3f, node.Number(name + "50% Distance", 100f)), none = node.Number(name + "0% Distance", 200f);
                if (none < half) none = 2f * half;
                float c = 1f, a = (255f - none / half) / Mathf.Max(1e-3f, none * none - none * half), b = 1f / half - a * half;
                if (b < 0f)
                {
                    // dips below the lamp first, so they flatten the start and rescale until the 50% spot is right again.
                    b = 0f;
                    a = 255f / (none * none);
                    c = 2f / (1f + a * half * half);
                    a *= c;
                }
                lamps.Add((node.Whole(name + "Control Point"), node.Vector(name + "Control Point Offset"), color, node.Flag(name + "Type 0=Point 1=Spot"), map, node.Vector(name + "Direction").normalized,
                    c, b, Mathf.Max(0f, a), none, Mathf.Cos(node.Number(name + "Spot Inner Cone", 30f) * Mathf.Deg2Rad), Mathf.Cos(node.Number(name + "Spot Outer Cone", 45f) * Mathf.Deg2Rad)));
            }
            float keep = node.Number("Initial Color Bias");
            bool floor = node.Flag("Clamp Minimum Light Value to Initial Color"), roof = node.Flag("Clamp Maximum Light Value to Initial Color"), normals = node.Flag("Compute Normals From Control Points"), soft = node.Flag("Half-Lambert Normals", true);
            Each(node, (p, _) =>
            {
                Vector3 total = p.Color * keep;
                foreach (var lamp in lamps)
                {
                    Vector3 center = Points[Index(lamp.Point)].Position, at = center + lamp.Offset, way = at - p.Position;
                    float distance = way.magnitude;
                    if (distance > lamp.End) continue;
                    if (distance > 0f) way /= distance;
                    float power = 1f / (lamp.K0 + lamp.K1 * distance + lamp.K2 * distance * distance);
                    if (lamp.Spot) power *= Mathf.Clamp01((Vector3.Dot(-way, lamp.Way) - lamp.Outer) / Mathf.Max(1e-4f, lamp.Inner - lamp.Outer));
                    if (normals)
                    {
                        float facing = Vector3.Dot((p.Position - center).normalized, way);
                        power *= soft ? Mathf.Pow(facing * .5f + .5f, 2f) : Mathf.Max(0f, facing);
                    }
                    total += (lamp.Map ? LightAt(at) : lamp.Color) * power;
                }
                total = Vector3.Max(total, floor ? p.Color : Vector3.zero);
                p.Color = Vector3.Min(total, roof ? p.Color : Vector3.one);
            });
        }

        private void AddForce(Node node)
        {
            int point = node.Whole("control point number");
            Func<Particle, float, Vector3> force;
            switch (node.Function)
            {
                case "random force":
                {
                    Vector3 min = node.Vector("min force"), max = node.Vector("max force");
                    force = (_, strength) => Scatter(min, max) * strength;
                    break;
                }
                case "twist around axis":
                {
                    float amount = node.Number("amount of force");
                    Vector3 axis = node.Vector("twist axis", Vector3.forward);
                    bool local = node.Flag("object local space axis 0/1");
                    force = (p, strength) =>
                    {
                        Vector3 around = (local ? Turn(0, axis) : axis).normalized, way = p.Position - Points[0].Position;
                        way -= around * Vector3.Dot(way, around);
                        return way.sqrMagnitude < 1e-6f ? Vector3.zero : Vector3.Cross(way.normalized, around) * (amount * strength);
                    };
                    break;
                }
                case "pull towards control point":
                {
                    float amount = node.Number("amount of force"), power = node.Number("falloff power", 2f);
                    force = (p, strength) =>
                    {
                        Vector3 way = p.Position - Points[Index(point)].Position;
                        float distance = way.magnitude;
                        return distance < 1e-3f ? Vector3.zero : way * (-amount * strength / distance * Mathf.Pow(distance, -power));
                    };
                    break;
                }
                default:
                    Unknown(node);
                    return;
            }
            forces.Add((Timing(node), force));
        }

        private void AddConstraint(Node node)
        {
            int point = node.Whole("control point number");
            Func<Particle, bool> hold;
            switch (node.Function)
            {
                case "constrain distance to control point":
                {
                    float near = node.Number("minimum distance"), far = node.Number("maximum distance", 100f);
                    Vector3 offset = node.Vector("offset of center");
                    bool world = node.Flag("global center point");
                    hold = p => Leash(p, world ? offset : Points[Index(point)].Position + Turn(point, offset), near, far);
                    break;
                }
                case "constrain distance to path between two control points":
                {
                    var path = new Path(node);
                    float near = node.Number("minimum distance"), start = node.Number("maximum distance", 100f), middle = node.Number("maximum distance middle", -1f), end = node.Number("maximum distance end", -1f), time = Mathf.Max(.001f, node.Number("travel time", 10f));
                    if (middle < 0f) middle = start;
                    if (end < 0f) end = middle;
                    float when = -1f;
                    Vector3 a = default, b = default, c = default;
                    hold = p =>
                    {
                        if (when != Now)
                        {
                            when = Now;
                            path.At(this, Now, out a, out b, out c);
                        }
                        float t = Mathf.Min(1f, Age(p) / time);
                        return Leash(p, Path.Curve(a, b, c, t), near, Lerp(Lerp(start, middle, t), Lerp(middle, end, t), t));
                    };
                    break;
                }
                case "prevent passing through a plane":
                {
                    Vector3 at = node.Vector("plane point"), normal = node.Vector("plane normal", Vector3.forward);
                    bool worldAt = node.Flag("global origin"), worldNormal = node.Flag("global normal");
                    hold = p =>
                    {
                        Vector3 up = (worldNormal ? normal : Turn(point, normal)).normalized, on = worldAt ? at : Points[Index(point)].Position + Turn(point, at);
                        float deep = Vector3.Dot(p.Position - on, up) - p.Value[Radius];
                        if (deep >= 0f) return false;
                        p.Position -= up * deep;
                        return true;
                    };
                    break;
                }
                case "collision via traces":
                {
                    float bounce = node.Number("amount of bounce"), slide = node.Number("amount of slide"), thick = node.Number("radius scale", 1f);
                    bool kill = node.Flag("kill particle on collision");
                    // HL2: collision modes 1 to 3 cache planes to save traces. every particle gets its own here.
                    hold = p =>
                    {
                        Vector3 delta = p.Position - p.Previous;
                        float length = delta.magnitude, reach = length + p.Value[Radius] * thick;
                        if (length <= 1e-5f || !Physics.Raycast(SourceBsp.World(p.Previous), SourceBsp.Direction(delta / length), out var hit, reach * SourceBsp.Units, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                        if (kill)
                        {
                            p.Value[Life] = 0f;
                            return true;
                        }
                        float part = Mathf.Clamp01(hit.distance / SourceBsp.Units / reach);
                        Vector3 normal = SourceBsp.Direction(hit.normal), speed = (delta - normal * (2f * Vector3.Dot(delta, normal))) * bounce + (delta - normal * Vector3.Dot(delta, normal)) * slide;
                        p.Position = p.Previous + delta * part;
                        if (bounce == 0f && slide == 0f) return true;
                        p.Position += speed * (1f - part);
                        p.Previous = p.Position - speed;
                        return true;
                    };
                    break;
                }
                default:
                    Unknown(node);
                    return;
            }
            constraints.Add((Timing(node), hold));
        }

        private static bool Leash(Particle p, Vector3 center, float near, float far)
        {
            Vector3 way = p.Position - center;
            float distance = way.magnitude;
            if (distance <= far && distance >= near) return false;
            p.Position = distance > 1e-6f ? center + way * ((distance > far ? far : near) / distance) : center + way;
            return true;
        }

        private void Move(Vector3 gravity, float drag, int passes)
        {
            float keep = Step / LastStep * Mathf.Pow(Mathf.Max(0f, 1f - drag), Step * 30f), square = Step * Step;
            Span<float> strengths = stackalloc float[Mathf.Min(forces.Count, 32)];
            for (int i = 0; i < strengths.Length; i++) strengths[i] = Strength(forces[i].Op);
            Span<bool> holding = stackalloc bool[Mathf.Min(constraints.Count, 32)];
            for (int i = 0; i < holding.Length; i++) holding[i] = Strength(constraints[i].Op) > 0f;
            foreach (var p in Particles)
            {
                Vector3 push = gravity;
                for (int i = 0; i < strengths.Length; i++) if (strengths[i] > 0f) push += forces[i].Force(p, strengths[i]);
                Vector3 next = p.Position + (p.Position - p.Previous) * keep + push * square;
                p.Previous = p.Position;
                p.Position = next;
                for (int pass = 0; pass < passes && holding.Length > 0; pass++)
                {
                    bool moved = false;
                    for (int i = 0; i < holding.Length; i++) if (holding[i]) moved |= constraints[i].Hold(p);
                    if (!moved || holding.Length == 1) break;
                }
            }
        }
    }
}
