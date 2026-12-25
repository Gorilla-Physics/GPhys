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
using UnityEngine;

namespace GPhys.Types.Choreo
{
    public readonly struct PhonemeInfo
    {
        public readonly string Name, Description;
        public readonly int Code;
        public readonly byte Packed;
        public readonly float Weight;
        public readonly bool Standard;
        public PhonemeInfo(string name, int code, byte packed, float weight, bool standard, string description)
        {
            Name = name; Code = code; Packed = packed; Weight = weight; Standard = standard; Description = description;
        }
    }

    public readonly struct Preset
    {
        public readonly int Code;
        public readonly float[] Pairs;
        public Preset(int code, float[] pairs) { Code = code; Pairs = pairs; }
    }

    public readonly struct FlexController
    {
        public readonly string Type, Name;
        public readonly float Min, Max;
        public bool Bone => Type == "head" || Type == "eyes" || Type == "body" || Type == "chest" || Type == "gesture";
        public FlexController(string type, string name, float min, float max)
        { Type = type; Name = name; Min = min; Max = max; }
    }

    public readonly struct FlexRule
    {
        public readonly int Desc, Start, Count;
        public FlexRule(int desc, int start, int count) { Desc = desc; Start = start; Count = count; }
    }

    public enum FlexCode : byte
    {
        Const = 1, Fetch1, Fetch2, Add, Sub, Mul, Div, Neg, Exp, Open, Close, Comma, Max, Min,
        TwoWay0, TwoWay1, NWay, Combo, Dominate, LowerEyelid, UpperEyelid
    }

    public readonly struct FlexOp
    {
        public readonly byte op;
        public readonly short index;
        public readonly float value;
        public FlexOp(byte code, short i, float v) { op = code; index = i; value = v; }
    }

    public static class FlexRules
    {
        public static int Controller(string name)
        {
            var c = SourceTables.Controllers;
            for (int i = 0; i < c.Length; i++)
                if (string.Equals(c[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        static float Unit(ReadOnlySpan<float> src, int i)
        {
            var c = SourceTables.Controllers[i];
            return c.Min == c.Max ? (src[i] >= c.Max ? 1 : 0) : Mathf.InverseLerp(c.Min, c.Max, src[i]);
        }

        public static void Run(ReadOnlySpan<float> src, Span<float> dest)
        {
            dest.Clear();
            foreach (var r in SourceTables.Rules)
                dest[r.Desc] = Evaluate(src, dest, SourceTables.Ops.AsSpan(r.Start, r.Count));
        }

        public static float Evaluate(ReadOnlySpan<float> src, ReadOnlySpan<float> dest, ReadOnlySpan<FlexOp> program)
        {
            Span<float> s = stackalloc float[32];
            int k = 0;
            foreach (var op in program)
            {
                int i = op.index;
                switch ((FlexCode)op.op)
                {
                    case FlexCode.Const: s[k++] = op.value; break;
                    case FlexCode.Fetch1: s[k++] = src[i]; break;
                    case FlexCode.Fetch2: s[k++] = dest[i]; break;
                    case FlexCode.Add: k--; s[k - 1] += s[k]; break;
                    case FlexCode.Sub: k--; s[k - 1] -= s[k]; break;
                    case FlexCode.Mul: k--; s[k - 1] *= s[k]; break;
                    case FlexCode.Div: k--; s[k - 1] = s[k] > .0001f ? s[k - 1] / s[k] : 0; break;
                    case FlexCode.Neg: s[k - 1] = -s[k - 1]; break;
                    case FlexCode.Max: k--; s[k - 1] = Math.Max(s[k - 1], s[k]); break;
                    case FlexCode.Min: k--; s[k - 1] = Math.Min(s[k - 1], s[k]); break;
                    case FlexCode.TwoWay0: s[k++] = Mathf.Clamp01(-src[i]); break;
                    case FlexCode.TwoWay1: s[k++] = Mathf.Clamp01(src[i]); break;
                    case FlexCode.Combo:
                    case FlexCode.Dominate:
                        int first = k - i;
                        float product = s[first];
                        for (int j = first + 1; j < k; j++) product *= s[j];
                        k = first;
                        if ((FlexCode)op.op == FlexCode.Combo) s[k++] = product;
                        else s[k - 1] *= 1 - product;
                        break;
                    case FlexCode.NWay:
                        k -= 4;
                        float x = src[(int)s[k + 3]];
                        float a = s[k - 1], b = s[k], c = s[k + 1], d = s[k + 2];
                        s[k - 1] = src[i] * (x <= a || x >= d ? 0 : x < b ? (x - a) / (b - a) : x > c ? (d - x) / (d - c) : 1);
                        break;
                    case FlexCode.LowerEyelid:
                    case FlexCode.UpperEyelid:
                        k -= 2;
                        int eye = (int)s[k - 1];
                        float gaze = eye < 0 ? 0 : 2 * Unit(src, eye) - 1;
                        float vertical = Unit(src, i), close = Unit(src, (int)s[k + 1]);
                        s[k - 1] = close * ((FlexCode)op.op == FlexCode.LowerEyelid
                            ? (1 - Math.Max(0, gaze)) * (1 - vertical) : (1 + Math.Min(0, gaze)) * vertical);
                        break;
                }
            }
            return s[0];
        }
    }

    public static class Visemes
    {
        static float[] Find(Preset[] presets, int code)
        {
            foreach (var p in presets) if (p.Code == code) return p.Pairs;
            return null;
        }

        static void Add(float[] pairs, float scale, Span<float> dest)
        {
            if (pairs == null || scale == 0) return;
            for (int i = 0; i < SourceTables.Keys.Length; i++)
                dest[SourceTables.Keys[i]] += scale * pairs[2 * i];
        }

        public static void Blend(int code, float intensity, float scale, Span<float> dest)
        {
            var normal = Find(SourceTables.Normal, code);
            if (normal == null) return;
            float amount = 2 * Mathf.Clamp(intensity, .4f, .6f);
            if (intensity > .6f || intensity < .4f)
            {
                bool strong = intensity > .6f;
                var other = Find(strong ? SourceTables.Strong : SourceTables.Weak, code);
                if (other != null)
                {
                    float f = strong ? (intensity - .6f) / .4f : (.4f - intensity) / .4f;
                    amount *= 1 - f;
                    Add(other, scale * f, dest);
                }
            }
            Add(normal, scale * amount, dest);
        }

        public static void Accumulate(SentenceData sentence, float time, float duration, Span<float> dest,
            float filter = .08f, bool crossfade = true)
        {
            var p = sentence.Phones;
            float intensity = sentence.Intensity(time, duration);
            float dt = Math.Max(.00001f, filter);
            for (int i = sentence.FirstEndingAfter(time); i < p.Length; i++)
            {
                var v = p[i];
                if (v.Start >= time + dt) break;
                if (time >= v.End) continue;
                if (crossfade && time > v.Start && i + 1 < p.Length)
                {
                    var next = p[i + 1];
                    float untilNext = (next.Start == v.End ? next.End : next.Start) - time;
                    dt = Math.Max(dt, Math.Min(v.End - v.Start, untilNext));
                }
                float scale = Math.Min(1, (v.End - time) / dt) - Math.Max(0, (v.Start - time) / dt);
                if (scale > 0) Blend(v.Code, intensity, scale, dest);
            }
        }
    }
}
