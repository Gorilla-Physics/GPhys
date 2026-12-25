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
using System.Globalization;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceToneMap
    {
        public const float DefaultMinimum = .5f;
        public const float DefaultMaximum = 2f;
        public const float DefaultBloom = 1f;
        public float min = DefaultMinimum, max = DefaultMaximum, rate = 1.5f;
        public float meteredExposure = 1f, manual, from, to, start, end;
        public float minBloom = DefaultBloom, maxBloom = DefaultBloom;

        internal float Minimum => min;
        internal float Maximum => max;
        internal int MeterSamples { get; private set; }
        internal float Exposure { get; private set; } = 1f;
        internal float Bloom => Mathf.Lerp(minBloom, maxBloom, Mathf.Clamp01(1f / Mathf.Max(Exposure, .01f)));
        internal bool Automatic => end <= start && manual <= 0f;

        internal void Initialize(float scale)
        {
            if (scale > 0f && float.IsFinite(scale)) Exposure = manual = Mathf.Clamp(scale, .01f, 32f);
        }

        internal void Meter(float brightPercentile, float median)
        {
            meteredExposure = Mathf.Max(.60f / Mathf.Max(.0001f, brightPercentile), .03f / Mathf.Max(.0001f, median));
            MeterSamples++;
        }

        internal void Update(float time, float delta)
        {
            if (end > start)
            {
                float fraction = Mathf.Clamp01((time - start) / (end - start));
                Exposure = Mathf.Lerp(from, to, fraction);
                if (fraction >= 1f)
                {
                    manual = to;
                    end = start;
                }
                return;
            }
            float goal = manual > 0f ? manual : Mathf.Clamp(meteredExposure, min, max);
            Exposure = Mathf.Lerp(Exposure, goal, 1f - Mathf.Exp(-rate * Mathf.Clamp(delta, 0f, .1f)));
        }

        internal bool Apply(string input, string parameter)
        {
            if (input == "usedefaultautoexposure") { min = DefaultMinimum; max = DefaultMaximum; return true; }
            if (input == "usedefaultbloomscale") { minBloom = maxBloom = DefaultBloom; return true; }
            var tokens = parameter.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0 || !Parse(tokens[0], out float value)) return false;
            switch (input)
            {
                case "settonemapscale":
                    manual = value > 0f ? Mathf.Clamp(value, .01f, 32f) : 0f;
                    end = start;
                    return true;
                case "blendtonemapscale":
                    if (tokens.Length < 2 || !Parse(tokens[1], out float seconds)) return false;
                    from = Exposure;
                    to = Mathf.Clamp(value, .01f, 32f);
                    start = Time.unscaledTime;
                    end = start + Mathf.Max(0f, seconds);
                    if (end == start) manual = to;
                    return true;
                case "settonemaprate": rate = Mathf.Clamp(value, .01f, 32f); return true;
                case "setautoexposuremin": min = Mathf.Clamp(value, .01f, 32f); max = Mathf.Max(min, max); return true;
                case "setautoexposuremax": max = Mathf.Clamp(value, .01f, 32f); min = Mathf.Min(min, max); return true;
                case "setbloomscale": minBloom = maxBloom = Mathf.Clamp(value, 0f, 16f); return true;
                case "setbloomscalerange":
                    if (tokens.Length < 2 || !Parse(tokens[1], out float minimum)) return false;
                    maxBloom = Mathf.Clamp(value, 0f, 16f);
                    minBloom = Mathf.Clamp(minimum, 0f, maxBloom);
                    return true;
                default: return false;
            }
        }

        private static bool Parse(string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);
    }
}
