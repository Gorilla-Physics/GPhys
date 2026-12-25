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
    internal sealed class Mdy
    {
        public bool Used;
        public bool Changing;

        public Dly Pdly;

        public float RampTime;

        public int MTime;
        public int MTimeCur;
        public float Depth;

        public int Mix;

        public Rmp RmpInterp;

        public bool PhaseInvert;

        public void Clear()
        {
            Used = false;
            Changing = false;
            Pdly = null;
            RampTime = 0f;
            MTime = 0;
            MTimeCur = 0;
            Depth = 0f;
            Mix = 0;
            RmpInterp = default;
            PhaseInvert = false;
        }
    }

    internal partial class DspEngine
    {
        private readonly Mdy[] _mdys = new Mdy[DspLimits.ModDelays];

        private void MdyInitAll()
        {
            for (int i = 0; i < _mdys.Length; i++)
            {
                if (_mdys[i] == null) _mdys[i] = new Mdy();
                _mdys[i].Clear();
            }
        }

        private void MdyFree(Mdy pmdy)
        {
            if (pmdy == null) return;

            DlyFree(pmdy.Pdly);
            pmdy.Clear();
        }

        private void MdyFreeAll()
        {
            for (int i = 0; i < _mdys.Length; i++)
                MdyFree(_mdys[i]);
        }

        private Mdy MdyAlloc(Dly pdly, float ramptime, float modtime, float depth, float mix)
        {
            if (pdly == null)
                return null;

            for (int i = 0; i < _mdys.Length; i++)
            {
                if (_mdys[i].Used) continue;

                Mdy pmdy = _mdys[i];
                pmdy.Clear();

                pmdy.Pdly = pdly;
                pmdy.Used = true;
                pmdy.RampTime = ramptime;
                pmdy.MTime = DspMath.SecToSamps(modtime);
                pmdy.MTimeCur = pmdy.MTime;
                pmdy.Depth = depth;
                pmdy.Mix = (int)(DspMath.PMAX * mix);
                pmdy.PhaseInvert = false;

                return pmdy;
            }

            Log.Warn("[SourceDsp] failed to allocate mod delay");
            return null;
        }

        internal static void MdyChangeVal(Mdy pmdy, int t)
        {
            t = Math.Min(pmdy.Pdly.D0, t);

            pmdy.Changing = true;

            pmdy.RmpInterp.Init(pmdy.RampTime, 0, DspMath.PMAX, false);

            pmdy.Pdly.TNew = t;
            pmdy.Pdly.Xf = 0;
        }

        internal static int MdyGetNext(Mdy pmdy, int x)
        {
            int xout;
            bool skipModulation = false;

            if (!pmdy.Changing)
            {
                xout = DlyGetNext(pmdy.Pdly, x);

                if (pmdy.MTime == 0)
                    skipModulation = true;
            }
            else
            {
                xout = DlyGetNextXfade(pmdy.Pdly, x);

                pmdy.Pdly.Xf = pmdy.RmpInterp.GetNext();

                if (pmdy.RmpInterp.HitEnd)
                {
                    DlyChangeVal(pmdy.Pdly, pmdy.Pdly.TNew);
                    pmdy.Pdly.T = pmdy.Pdly.TNew;
                    pmdy.Changing = false;
                }
            }

            if (!skipModulation && pmdy.MTime != 0)
            {
                int cur = pmdy.MTimeCur--;

                if (cur == 0)
                {
                    pmdy.MTimeCur = pmdy.MTime;

                    int d0 = pmdy.Pdly.D0;

                    float d1 = d0 * (1.0f - pmdy.Depth);

                    int dnew = DspRandom.Int((int)d1, d0);

                    MdyChangeVal(pmdy, dnew);
                }
            }

            if (pmdy.PhaseInvert)
                xout = -xout;

            if (pmdy.Mix == DspMath.PMAX)
                return xout;

            if (pmdy.Mix == DspMath.PMAX / 2)
                return (xout + x) >> 1;

            return x + (((xout - x) * pmdy.Mix) >> DspMath.PBITS);
        }

        private static void MdyGetNextN(Mdy pmdy, SamplePair[] buffer, int sampleCount, int op)
        {
            switch (op)
            {
                default:
                case DspOp.Left:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = MdyGetNext(pmdy, buffer[i].Left);
                    return;
                case DspOp.Right:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Right = MdyGetNext(pmdy, buffer[i].Right);
                    return;
                case DspOp.LeftDuplicate:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = buffer[i].Right = MdyGetNext(pmdy, buffer[i].Left);
                    return;
            }
        }

        private static readonly PrmRange[] MdyRng =
        {
            new PrmRange(0, DlyType.Max),
            new PrmRange(0.0f, 1000.0f),
            new PrmRange(0.0f, 0.99f),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0, FltType.Max),
            new PrmRange(10.0f, 22050.0f),
            new PrmRange(100.0f, 11025.0f),
            new PrmRange(0, Quality.Max),
            new PrmRange(0.01f, 200.0f),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.01f, 100.0f),
            new PrmRange(0.0f, 1.0f),
        };

        private Mdy MdyParams(Prc pprc)
        {
            float ramptime = pprc.Prm[MdyParam.ModGlide] / 1000.0f;

            float modtime = 0.0f;
            if (pprc.Prm[MdyParam.ModRate] != 0.0f)
                modtime = 1.0f / pprc.Prm[MdyParam.ModRate];

            float depth = pprc.Prm[MdyParam.ModDepth];
            float mix = pprc.Prm[MdyParam.Mix];

            Dly pdly = DlyParams(pprc);

            if (pdly == null)
                return null;

            return MdyAlloc(pdly, ramptime, modtime, depth, mix);
        }

        private object MdyVParams(Prc p)
        {
            PrcCheckParams(p, MdyRng);
            return MdyParams(p);
        }

        internal static void MdyMod(Mdy pmdy, float v)
        {
            int d0 = pmdy.Pdly.D0;

            if (v < -2.0f)
            {
                v = v + 10.0f;
                pmdy.PhaseInvert = true;
            }
            else
            {
                pmdy.PhaseInvert = false;
            }

            float v2 = -(v + 1.0f) / 2.0f;

            d0 = d0 + (int)(d0 * v2);

            MdyChangeVal(pmdy, d0);
        }
    }
}
