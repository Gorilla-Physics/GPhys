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
    public enum Interpolator : byte
    {
        Default, CatmullX, EaseIn, EaseOut, EaseInOut, BSpline, Linear, Kochanek, Early, Late,
        Cubic, Catmull, Normalized, Tangent, Exponential, Hold
    }
    public enum CurveType : ushort
    {
        Default = 0, Catmull = 0x101, EaseInOut = 0x203, EaseIn = 0x202, EaseOut = 0x303,
        BSpline = 0x505, Linear = 0x606, Kochanek = 0x707, Early = 0x808, Late = 0x909,
        Cubic = 0xa0a, LinearHold = 0x60f, HoldLinear = 0xf06
    }
    [Serializable]
    public struct ExpressionSample
    {
        public float time, value;
        public int curve;
        public ExpressionSample(float time, float value, int curve = 0)
        { this.time = time; this.value = value; this.curve = curve; }
    }
    [Serializable]
    public struct Edge
    {
        public bool active;
        public float zero;
        public int curve;
    }
    [Serializable]
    public sealed class Ramp
    {
        public Edge left, right;
        public ExpressionSample[] samples = Array.Empty<ExpressionSample>();

        ExpressionSample At(int i, float duration, float zero)
        {
            if (i >= 0 && i < samples.Length) return samples[i];
            var edge = i < 0 ? left : right;
            return new ExpressionSample(i < 0 ? 0 : duration, edge.active ? edge.zero : zero, edge.active ? edge.curve : 0);
        }

        public float Sample(float t, float duration, bool flex = false, float zero = 0, int fallback = 0x101)
        {
            int l = 0, r = samples.Length;
            if (r == 0) return flex ? (left.active ? left.zero : zero) : 1;
            while (l < r)
            {
                int m = (l + r) / 2;
                if (samples[m].time < t || (flex && samples[m].time == t)) l = m + 1; else r = m;
            }
            var p = At(l - 2, duration, zero); var a = At(l - 1, duration, zero);
            var b = At(l, duration, zero); var n = At(l + 1, duration, zero);
            if (!flex)
            {
                if (l < 2) p.time = a.time;
                if (l + 1 >= samples.Length) n.time = b.time;
                if (a.curve == 0) a.curve = fallback;
                if (b.curve == 0) b.curve = fallback;
            }
            float f = b.time > a.time ? Mathf.Clamp01((t - a.time) / (b.time - a.time)) : 0;
            var first = (Interpolator)(a.curve & 255);
            var last = (Interpolator)(b.curve >> 8);
            if (first == Interpolator.Hold) return Mathf.Clamp01(a.value);
            if (last == Interpolator.Hold) return Mathf.Clamp01(b.value);
            float value = Curves.Interpolate(first, p, a, b, n, f);
            if (first != last) value = Mathf.Lerp(value, Curves.Interpolate(last, p, a, b, n, f), f);
            return Mathf.Clamp01(value);
        }
    }

    [Serializable]
    public sealed class FlexAnimationTrack
    {
        public string name = "";
        public bool active = true, combo;
        public float min, max = 1;
        public Ramp magnitude = new Ramp(), balance = new Ramp();
        public float Sample(float t, float duration, int side)
        {
            float v = magnitude.Sample(t, duration, true, min == max ? 0 : -min / (max - min));
            if (min != max) v = min + (max - min) * v;
            if (!combo) return v;
            float b = balance.Sample(t, duration, true, .5f);
            return v * Mathf.Clamp01(2 * (side == 0 ? 1 - b : b));
        }
    }

    public static class Curves
    {
        public static float Catmull(float p, float a, float b, float n, float t) =>
            a + .5f * t * (b - p + t * (2 * p - 5 * a + 4 * b - n + t * (-p + 3 * a - 3 * b + n)));

        public static float Interpolate(Interpolator type, ExpressionSample prev, ExpressionSample start,
            ExpressionSample end, ExpressionSample next, float t)
        {
            float p = prev.value, a = start.value, b = end.value, n = next.value;
            float dt = end.time - start.time, before = start.time - prev.time, after = next.time - end.time;
            float t2 = t * t, t3 = t * t2;
            switch (type)
            {
                case Interpolator.Hold: return a;
                case Interpolator.Linear: return a + (b - a) * t;
                case Interpolator.EaseIn: return a + (b - a) * Mathf.Sin(Mathf.PI * t * .5f);
                case Interpolator.EaseOut: return a + (b - a) * (1 - Mathf.Cos(Mathf.PI * t * .5f));
                case Interpolator.EaseInOut:
                case Interpolator.Cubic: return a + (b - a) * t2 * (3 - 2 * t);
                case Interpolator.Exponential: return dt > 0 ? a + (b - a) * (1 - Mathf.Pow(.001f, t)) : a;
                case Interpolator.BSpline: return (p + 4 * a + b + 3 * t * (b - p) + 3 * t2 * (p - 2 * a + b) + t3 * (-p + 3 * a - 3 * b + n)) / 6;
                case Interpolator.Catmull: return Catmull(p, a, b, n, t);
                case Interpolator.Tangent: return .5f * (b - p + 2 * t * (2 * p - 5 * a + 4 * b - n) + 3 * t2 * (-p + 3 * a - 3 * b + n));
                case Interpolator.Normalized:
                    float distance = new Vector2(dt, b - a).magnitude;
                    p = a + distance * new Vector2(-before, p - a).normalized.y;
                    n = b + distance * new Vector2(after, n - b).normalized.y;
                    return Catmull(p, a, b, n, t);
            }
            if (dt != 0 && before != 0) p = a + (p - a) * dt / before;
            if (dt != 0 && after != 0) n = b + (n - b) * dt / after;
            if (type != Interpolator.Kochanek && type != Interpolator.Early && type != Interpolator.Late)
                return Catmull(p, a, b, n, t);
            float bias = type == Interpolator.Early ? -1 : type == Interpolator.Late ? 1 : 0;
            float m0 = .115f * (1.77f * (1 + bias) * (a - p) + .23f * (1 - bias) * (b - a));
            float m1 = .115f * (.23f * (1 + bias) * (b - a) + 1.77f * (1 - bias) * (n - b));
            return a + (b - a) * (3 * t2 - 2 * t3) + m0 * (t3 - 2 * t2 + t) + m1 * (t3 - t2);
        }
    }
}
