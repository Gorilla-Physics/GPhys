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

namespace GPhys.Types.SourceDsp
{
    internal static class DspMath
    {
        public const int PBITS = 12;
        public const int PMAX = 1 << PBITS;

        public const int FIX20_BITS = 20;
        public const int FIX20_SCALE = 1 << FIX20_BITS;
        public const int FIX20_INTMAX = (1 << (32 - FIX20_BITS)) - 1;

        public const int ReferenceDmaSpeed = 44100;

        public static int SoundDmaSpeed = ReferenceDmaSpeed;

        public const float SourceToUnity = 0.0254f;
        public const float UnityToSource = 1f / SourceToUnity;

        public static int MsecToSamps(float ms) => (int)((ms * SoundDmaSpeed) / 1000f);

        public static int MsecToSamps(int ms) => (ms * SoundDmaSpeed) / 1000;

        public static int SecToSamps(float sec) => (int)(sec * SoundDmaSpeed);

        public static int FloatToFix20(float a) => (int)(a * FIX20_SCALE);

        public static int IntToFix20(int a) => a << FIX20_BITS;

        public static float Fix20ToFloat(int a) => a / (float)FIX20_SCALE;

        public static int Fix20IntPart(int a) => a >> FIX20_BITS;

        public static int Fix20FracPart(int a) => a - ((a >> FIX20_BITS) << FIX20_BITS);

        public static int Xfade(int y1, int y2, int r) => y2 + (((y1 - y2) * r) >> PBITS);

        public static int XfadeExp(int y1, int y2, int r) => y2 + (((((y1 - y2) * r) >> PBITS) * r) >> PBITS);

        public static int Sign(int d) => d < 0 ? -1 : 1;

        public static int Sign(float d) => d < 0f ? -1 : 1;

        public static int ClampI(int x, int min, int max) => x < min ? min : (x > max ? max : x);

        public static float ClampF(float x, float min, float max) => x < min ? min : (x > max ? max : x);

        public static int Clip(int v) => v < -32767 ? -32767 : (v > 32767 ? 32767 : v);

        public static float GainToDb(float gain) => 20f * (float)Math.Log(gain);

        public static float DbToGain(float db) => (float)Math.Pow(10.0, db / 20.0);

        public static float GainToAmplitude(float gain) => gain * 32768f;

        public static float AmplitudeToGain(float amplitude) => amplitude / 32768f;

        public static float PercentDifference(float a, float b)
        {
            float smaller = Math.Min(a, b);
            float larger = Math.Max(a, b);
            if (larger == 0f) return 0f;
            return (larger - smaller) / larger;
        }

        public static bool Between(float a, float b, float c) => a > b && a <= c;
    }

    internal static class PrcType
    {
        public const int Null = 0;
        public const int Dly = 1;
        public const int Rva = 2;
        public const int Flt = 3;
        public const int Crs = 4;
        public const int Ptc = 5;
        public const int Env = 6;
        public const int Lfo = 7;
        public const int Efo = 8;
        public const int Mdy = 9;
        public const int Dfr = 10;
        public const int Amp = 11;
    }

    internal static class DspOp
    {
        public const int Left = 0;
        public const int Right = 1;
        public const int LeftDuplicate = 2;
    }

    internal static class FltType
    {
        public const int LowPass = 0;
        public const int HighPass = 1;
        public const int BandPass = 2;
        public const int Max = BandPass;

        public const int MaxOrder = 12;
    }

    internal static class Quality
    {
        public const int Lo = 0;
        public const int Med = 1;
        public const int Hi = 2;
        public const int VHi = 3;
        public const int Max = VHi;
    }

    internal static class DlyType
    {
        public const int Plain = 0;
        public const int AllPass = 1;
        public const int LowPass = 2;
        public const int Linear = 3;
        public const int FLinear = 4;
        public const int LowPass4Tap = 5;
        public const int Plain4Tap = 6;
        public const int Max = Plain4Tap;

        public static bool HasMultiTap(int t) => t == LowPass4Tap || t == Plain4Tap;

        public static bool HasFilter(int t) => t == FLinear || t == LowPass || t == LowPass4Tap;

        public const float TapFeedbackGain = 0.25f;
        public const float NormalizingReductionMax = 0.25f;
    }

    internal static class LfoType
    {
        public const int Sin = 0;
        public const int Tri = 1;
        public const int Sqr = 2;
        public const int Saw = 3;
        public const int Rnd = 4;
        public const int LogIn = 5;
        public const int LogOut = 6;
        public const int LinIn = 7;
        public const int LinOut = 8;
        public const int Max = LinOut;
        public const int Count = 9;

        public const int Samples = 512;
        public const int Bits = 14;
        public const int Amp = (1 << Bits) - 1;
    }

    internal static class EnvType
    {
        public const int Lin = 0;
        public const int Exp = 1;
        public const int Max = Exp;
        public const int Ramps = 4;
        public const int Bits = 14;
    }

    internal static class PsetType
    {
        public const int Simple = 0;
        public const int Linear = 1;
        public const int Parallel2 = 5;
        public const int Parallel4 = 6;
        public const int Parallel5 = 7;
        public const int Feedback = 8;
        public const int Feedback3 = 9;
        public const int Feedback4 = 10;
        public const int Mod = 11;
        public const int Mod2 = 12;
        public const int Mod3 = 13;
    }

    internal static class DspLimits
    {
        public const int Filters = 192;
        public const int Delays = 128;
        public const int ModDelays = 64;
        public const int Reverbs = 64;
        public const int ReverbDelays = 12;
        public const int Diffusors = 64;
        public const int DiffusorDelays = 16;
        public const int Lfos = 16;
        public const int Pitches = 64;
        public const int Envelopes = 64;
        public const int Gates = 64;
        public const int Choruses = 64;
        public const int Amps = 64;
        public const int Presets = 64;
        public const int PresetProcs = 5;
        public const int PresetStates = PresetProcs + 3;
        public const int Dsps = 64;
        public const int DspChanMax = 5;
        public const int PrcParams = 16;
    }

    internal static class FltParam
    {
        public const int FType = 0;
        public const int Cutoff = 1;
        public const int QWidth = 2;
        public const int Quality = 3;
        public const int Gain = 4;
        public const int Count = 5;
    }

    internal static class DlyParam
    {
        public const int DType = 0;
        public const int Delay = 1;
        public const int Feedback = 2;
        public const int Gain = 3;
        public const int FType = 4;
        public const int Cutoff = 5;
        public const int QWidth = 6;
        public const int Quality = 7;
        public const int Tap1 = 8;
        public const int Tap2 = 9;
        public const int Tap3 = 10;
        public const int Count = 11;
    }

    internal static class MdyParam
    {
        public const int ModRate = 8;
        public const int ModDepth = 9;
        public const int ModGlide = 10;
        public const int Mix = 11;
        public const int BXfade = 12;
        public const int Count = 13;
    }

    internal static class RvaParam
    {
        public const int SizeMax = 0;
        public const int SizeMin = 1;
        public const int NumDelays = 2;
        public const int Feedback = 3;
        public const int Gain = 4;
        public const int Cutoff = 5;
        public const int FParallel = 6;
        public const int ModDly = 7;
        public const int ModRate = 8;
        public const int Width = 9;
        public const int Depth = 10;
        public const int Height = 11;
        public const int FbWidth = 12;
        public const int FbDepth = 13;
        public const int FbHeight = 14;
        public const int FTaps = 15;
        public const int Count = 16;
    }

    internal static class DfrParam
    {
        public const int Size = 0;
        public const int NumDelays = 1;
        public const int Feedback = 2;
        public const int Gain = 3;
        public const int Count = 4;
    }

    internal static class LfoParam
    {
        public const int Wav = 0;
        public const int Rate = 1;
        public const int FOneShot = 2;
        public const int Gain = 3;
        public const int Count = 4;
    }

    internal static class PtcParam
    {
        public const int Pitch = 0;
        public const int TimeSlice = 1;
        public const int XFade = 2;
        public const int Count = 3;
    }

    internal static class EnvParam
    {
        public const int Type = 0;
        public const int Amp1 = 1;
        public const int Amp2 = 2;
        public const int Amp3 = 3;
        public const int Attack = 4;
        public const int Decay = 5;
        public const int Sustain = 6;
        public const int Release = 7;
        public const int FExp = 8;
        public const int Count = 9;
    }

    internal static class EfoParam
    {
        public const int Threshold = 0;
        public const int Attack = 1;
        public const int Decay = 2;
        public const int Exp = 3;
        public const int Count = 4;
    }

    internal static class CrsParam
    {
        public const int LfoType = 0;
        public const int Rate = 1;
        public const int Depth = 2;
        public const int Mix = 3;
        public const int Count = 4;
    }

    internal static class AmpParam
    {
        public const int Gain = 0;
        public const int VThresh = 1;
        public const int DistMix = 2;
        public const int VFeed = 3;
        public const int ModRate = 4;
        public const int ModDepth = 5;
        public const int ModGlide = 6;
        public const int Rand = 7;
        public const int Count = 8;
    }

    internal readonly struct PrmRange
    {
        public readonly float Lo;
        public readonly float Hi;

        public PrmRange(float lo, float hi)
        {
            Lo = lo;
            Hi = hi;
        }
    }
}
