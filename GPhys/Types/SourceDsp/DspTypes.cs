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
using System.Diagnostics;

namespace GPhys.Types.SourceDsp
{
    internal struct SamplePair
    {
        public int Left;
        public int Right;
    }

    internal static class DspClock
    {
        private static readonly Stopwatch Timer = Stopwatch.StartNew();

        internal static uint? Override;

        public static uint MsTime => Override ?? (uint)Timer.ElapsedMilliseconds;
    }

    internal static class DspRandom
    {
        private static readonly Random Rng = new Random(0x44535021);

        public static int Int(int min, int max)
        {
            if (max <= min) return min;
            return min + Rng.Next((max - min) + 1);
        }

        public static float Float(float min, float max)
        {
            if (max <= min) return min;
            return min + (float)Rng.NextDouble() * (max - min);
        }
    }

    internal struct Pos
    {
        public int Step;
        public int CStep;
        public int Position;
        public int D;

        public void Init(int d, float fstep)
        {
            float step = fstep;

            if ((int)step > DspMath.FIX20_INTMAX)
                step = (step - (int)step) + DspMath.FIX20_INTMAX;

            Step = DspMath.FloatToFix20(step);
            CStep = 0;
            Position = 0;
            D = d;
        }

        public void ChangeVal(float fstepnew) => Step = DspMath.FloatToFix20(fstepnew);

        public int GetNext()
        {
            CStep += Step;
            Position += DspMath.Fix20IntPart(CStep);
            CStep = DspMath.Fix20FracPart(CStep);

            Position = DspPrimitives.PosWrap(D, Position);

            return Position;
        }
    }

    internal struct PosOne
    {
        public Pos P;
        public bool HitEnd;

        public void Init(int d, float fstep)
        {
            P.Init(d, fstep);
            HitEnd = false;
        }

        public int GetNext()
        {
            int pos = P.Position;

            if (HitEnd)
                return pos;

            P.CStep += P.Step;
            P.Position += DspMath.Fix20IntPart(P.CStep);
            P.CStep = DspMath.Fix20FracPart(P.CStep);

            if (P.Step == 0 || P.Position < 0 || P.Position >= P.D)
                HitEnd = true;
            else
                pos = P.Position;

            return pos;
        }
    }

    internal struct Rmp
    {
        public int InitVal;
        public int Target;
        public int RampSign;
        public uint EndRampTimeInMs;

        public int YPrev;
        public bool HitEnd;
        public bool EndAtTime;

        public PosOne Ps;

        public void Init(float ramptime, int initval, int targetval, bool bEndAtTime)
        {
            this = default;

            int run = (int)(ramptime * DspMath.SoundDmaSpeed);
            int rise = targetval - initval;

            int absRise = Math.Abs(rise);
            float step = run != 0 ? Math.Abs((float)rise) / run : 0f;

            Ps.Init(absRise, step);

            YPrev = initval;
            InitVal = initval;
            Target = targetval;
            RampSign = DspMath.Sign(rise);

            float minRampTime = Math.Max(ramptime, 0.016f);
            EndRampTimeInMs = DspClock.MsTime + (uint)(minRampTime * 1000f);
            EndAtTime = bEndAtTime;
        }

        public void SetNext(float ramptime, int targetval) => Init(ramptime, YPrev, targetval, EndAtTime);

        public void SetEnd() => HitEnd = true;

        public int GetNext()
        {
            if (HitEnd)
                return YPrev;

            int d = Ps.GetNext();

            if (Ps.HitEnd)
                HitEnd = true;

            int y = RampSign > 0 ? InitVal + d : InitVal - d;

            if (EndAtTime)
            {
                if (Math.Abs(y - YPrev) >= 1)
                    YPrev += RampSign;
            }
            else
            {
                YPrev = y;
            }

            return YPrev;
        }

        public int GetCurrent() => YPrev;
    }
}
