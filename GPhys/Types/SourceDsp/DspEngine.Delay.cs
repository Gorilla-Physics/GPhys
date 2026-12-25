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
    internal sealed class Dly
    {
        public bool Used;
        public int Type;

        public int D;
        public int T;
        public int TNew;
        public int Xf;
        public int T1, T2, T3;
        public int A1, A2, A3;
        public int D0;

        public int P;
        public int[] W;

        public int A;
        public int B;

        public Flt Pflt;

        public void Clear()
        {
            Used = false;
            Type = 0;
            D = T = TNew = Xf = 0;
            T1 = T2 = T3 = 0;
            A1 = A2 = A3 = 0;
            D0 = 0;
            P = 0;
            A = B = 0;
            Pflt = null;
        }
    }

    internal partial class DspEngine
    {
        private readonly Dly[] _dlys = new Dly[DspLimits.Delays];

        private void DlyInitAll()
        {
            for (int i = 0; i < _dlys.Length; i++)
            {
                if (_dlys[i] == null) _dlys[i] = new Dly();
                _dlys[i].Clear();
            }
        }

        private void DlyFree(Dly pdly)
        {
            if (pdly == null) return;

            FltFree(pdly.Pflt);
            pdly.Clear();
        }

        private void DlyFreeAll()
        {
            for (int i = 0; i < _dlys.Length; i++)
                DlyFree(_dlys[i]);
        }

        internal static float DlyNormalizeFeedback(int dmin, float fbmin, int dly)
        {
            if (dmin == 0) return fbmin;
            return (float)Math.Pow(fbmin, (double)dly / dmin);
        }

        private static void DlySetNormalizingGain(Dly pdly, int feedback)
        {
            float fb = feedback / (float)DspMath.PMAX;
            fb = Math.Min(fb, 0.999f);

            int b = pdly.B != 0 ? pdly.B : DspMath.PMAX;

            float fgain = 1.0f / (1.0f - fb);

            float gain = (int)((1.0f / fgain) * DspMath.PMAX);

            gain = gain * 4;

            gain = DspMath.ClampF(gain, DspMath.PMAX * DlyType.NormalizingReductionMax, DspMath.PMAX);

            gain = (b / (float)DspMath.PMAX) * gain;

            pdly.B = (int)gain;
        }

        private Dly DlyAllocLp(int d, int a, int b, int type, int m, int l, int[] fa, int[] fb)
        {
            Dly pdly = null;

            for (int i = 0; i < _dlys.Length; i++)
            {
                if (!_dlys[i].Used)
                {
                    pdly = _dlys[i];
                    pdly.Clear();
                    break;
                }
            }

            if (pdly == null)
            {
                Log.Warn("[SourceDsp] failed to allocate delay line");
                return null;
            }

            int feedback = a;

            if (DlyType.HasMultiTap(type))
            {
                b = (int)(b * DlyType.TapFeedbackGain);
            }

            if (DlyType.HasFilter(type))
            {
                float gain = a / (float)DspMath.PMAX;

                pdly.Pflt = FltAlloc(0, m, l, fa, fb, gain);
                if (pdly.Pflt == null)
                {
                    Log.Warn("[SourceDsp] failed to allocate filter for delay line");
                    return null;
                }
            }

            int need = d + 1;
            if (pdly.W == null || pdly.W.Length < need)
                pdly.W = new int[need];
            else
                Array.Clear(pdly.W, 0, pdly.W.Length);

            pdly.Type = type;
            pdly.D = d;
            pdly.T = d;
            pdly.TNew = d;
            pdly.Xf = 0;
            pdly.D0 = d;
            pdly.P = 0;
            pdly.A = Math.Min(a, DspMath.PMAX - 1);
            pdly.B = b;
            pdly.Used = true;

            if (type == DlyType.Linear || type == DlyType.FLinear)
            {
                pdly.A = 0;
                pdly.B = DspMath.PMAX;
            }
            else
            {
                DlySetNormalizingGain(pdly, feedback);
            }

            if (DlyType.HasMultiTap(type))
                DlyChangeTaps(pdly, d, d, d, d);

            return pdly;
        }

        private Dly DlyAlloc(int d, int a, int b, int type) => DlyAllocLp(d, a, b, type, 0, 0, _dlyNullCoef, _dlyNullCoef);

        private readonly int[] _dlyNullCoef = new int[FltType.MaxOrder + 1];

        private static readonly PrmRange[] DlyRng =
        {
            new PrmRange(0, DlyType.Max),
            new PrmRange(-1.0f, 1000.0f),
            new PrmRange(0.0f, 0.99f),
            new PrmRange(0.0f, 10.0f),
            new PrmRange(0, FltType.Max),
            new PrmRange(10.0f, 22050.0f),
            new PrmRange(100.0f, 11025.0f),
            new PrmRange(0, Quality.Max),
            new PrmRange(-1.0f, 1000.0f),
            new PrmRange(-1.0f, 1000.0f),
            new PrmRange(-1.0f, 1000.0f),
        };

        private Dly DlyParams(Prc pprc)
        {
            Dly pdly = null;

            float delay = Math.Abs(pprc.Prm[DlyParam.Delay]);
            float feedback = pprc.Prm[DlyParam.Feedback];
            float gain = pprc.Prm[DlyParam.Gain];
            int type = (int)pprc.Prm[DlyParam.DType];

            float ftype = pprc.Prm[DlyParam.FType];
            float cutoff = pprc.Prm[DlyParam.Cutoff];
            float qwidth = pprc.Prm[DlyParam.QWidth];
            float qual = pprc.Prm[DlyParam.Quality];

            float t1 = Math.Abs(pprc.Prm[DlyParam.Tap1]);
            float t2 = Math.Abs(pprc.Prm[DlyParam.Tap2]);
            float t3 = Math.Abs(pprc.Prm[DlyParam.Tap3]);

            int d = DspMath.MsecToSamps(delay);
            int a = (int)(feedback * DspMath.PMAX);
            int b = (int)(gain * DspMath.PMAX);

            switch (type)
            {
                case DlyType.Plain:
                case DlyType.Plain4Tap:
                case DlyType.AllPass:
                case DlyType.Linear:
                    pdly = DlyAlloc(d, a, b, type);
                    break;

                case DlyType.FLinear:
                case DlyType.LowPass:
                case DlyType.LowPass4Tap:
                    {
                        Prc prcf = _scratchPrc;
                        prcf.Reset();
                        prcf.Prm[FltParam.Quality] = qual;
                        prcf.Prm[FltParam.Cutoff] = cutoff;
                        prcf.Prm[FltParam.FType] = ftype;
                        prcf.Prm[FltParam.QWidth] = qwidth;
                        prcf.Prm[FltParam.Gain] = 1.0f;

                        Flt pflt = FltParams(prcf);

                        if (pflt == null)
                        {
                            Log.Warn("[SourceDsp] failed to allocate filter");
                            return null;
                        }

                        pdly = DlyAllocLp(d, a, b, type, pflt.M, pflt.L, pflt.A, pflt.B);

                        FltFree(pflt);
                        break;
                    }
            }

            if (pdly != null && DlyType.HasMultiTap(type))
                DlyChangeTaps(pdly, d, DspMath.MsecToSamps(t1), DspMath.MsecToSamps(t2), DspMath.MsecToSamps(t3));

            return pdly;
        }

        private readonly Prc _scratchPrc = new Prc();

        private object DlyVParams(Prc p)
        {
            PrcCheckParams(p, DlyRng);
            return DlyParams(p);
        }

        internal static int DlyGetNext(Dly pdly, int x)
        {
            switch (pdly.Type)
            {
                default:
                case DlyType.Plain:
                    return DspPrimitives.ReverbSimple(pdly.D, pdly.T, pdly.W, ref pdly.P, pdly.A, pdly.B, x);
                case DlyType.AllPass:
                    return DspPrimitives.DelayAllpass(pdly.D, pdly.T, pdly.W, ref pdly.P, pdly.A, pdly.B, x);
                case DlyType.LowPass:
                    return DspPrimitives.DelayLowPass(pdly.D, pdly.T, pdly.W, ref pdly.P, pdly.A, pdly.B,
                        pdly.Pflt.A, pdly.Pflt.L, pdly.Pflt.B, pdly.Pflt.W, x);
                case DlyType.Linear:
                    return DspPrimitives.DelayLinear(pdly.D, pdly.T, pdly.W, ref pdly.P, x);
                case DlyType.FLinear:
                    return DspPrimitives.DelayLinearLowPass(pdly.D, pdly.T, pdly.W, ref pdly.P, pdly.A, pdly.B,
                        pdly.Pflt.A, pdly.Pflt.L, pdly.Pflt.B, pdly.Pflt.W, x);
                case DlyType.Plain4Tap:
                    return DspPrimitives.ReverbSimpleMultitap(pdly.D, pdly.T, pdly.T1, pdly.T2, pdly.T3, pdly.W, ref pdly.P, pdly.A, pdly.B, x);
                case DlyType.LowPass4Tap:
                    return DspPrimitives.DelayLowpassMultitap(pdly.D, pdly.T, pdly.T1, pdly.T2, pdly.T3, pdly.W, ref pdly.P, pdly.A, pdly.B,
                        pdly.Pflt.A, pdly.Pflt.L, pdly.Pflt.B, pdly.Pflt.W, x);
            }
        }

        internal static int DlyGetNextXfade(Dly pdly, int x)
        {
            switch (pdly.Type)
            {
                default:
                case DlyType.Plain:
                    return DspPrimitives.ReverbSimpleXfade(pdly.D, pdly.T, pdly.TNew, pdly.Xf, pdly.W, ref pdly.P, pdly.A, pdly.B, x);
                case DlyType.AllPass:
                    return DspPrimitives.DelayAllpassXfade(pdly.D, pdly.T, pdly.TNew, pdly.Xf, pdly.W, ref pdly.P, pdly.A, pdly.B, x);
                case DlyType.LowPass:
                    return DspPrimitives.DelayLowpassXfade(pdly.D, pdly.T, pdly.TNew, pdly.Xf, pdly.W, ref pdly.P, pdly.A, pdly.B,
                        pdly.Pflt.A, pdly.Pflt.L, pdly.Pflt.B, pdly.Pflt.W, x);
                case DlyType.Linear:
                    return DspPrimitives.DelayLinearXfade(pdly.D, pdly.T, pdly.TNew, pdly.Xf, pdly.W, ref pdly.P, x);
                case DlyType.FLinear:
                    return DspPrimitives.DelayLinearLowpassXfade(pdly.D, pdly.T, pdly.TNew, pdly.Xf, pdly.W, ref pdly.P, pdly.A, pdly.B,
                        pdly.Pflt.A, pdly.Pflt.L, pdly.Pflt.B, pdly.Pflt.W, x);
                case DlyType.Plain4Tap:
                    return DspPrimitives.ReverbSimpleMultitapXfade(pdly.D, pdly.T, pdly.TNew, pdly.Xf, pdly.T1, pdly.T2, pdly.T3,
                        pdly.W, ref pdly.P, pdly.A, pdly.B, x);
                case DlyType.LowPass4Tap:
                    return DspPrimitives.DelayLowpassMultitapXfade(pdly.D, pdly.T, pdly.TNew, pdly.Xf, pdly.T1, pdly.T2, pdly.T3,
                        pdly.W, ref pdly.P, pdly.A, pdly.B, pdly.Pflt.A, pdly.Pflt.L, pdly.Pflt.B, pdly.Pflt.W, x);
            }
        }

        private static void DlyGetNextN(Dly pdly, SamplePair[] buffer, int sampleCount, int op)
        {
            switch (op)
            {
                default:
                case DspOp.Left:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = DlyGetNext(pdly, buffer[i].Left);
                    return;
                case DspOp.Right:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Right = DlyGetNext(pdly, buffer[i].Right);
                    return;
                case DspOp.LeftDuplicate:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = buffer[i].Right = DlyGetNext(pdly, buffer[i].Left);
                    return;
            }
        }

        internal static void DlyChangeTaps(Dly pdly, int t0, int t1, int t2, int t3)
        {
            if (pdly == null) return;

            for (int i = 0; i < 4; i++)
            {
                if (t0 > t1) { int tmp = t0; t0 = t1; t1 = tmp; }
                if (t1 > t2) { int tmp = t1; t1 = t2; t2 = tmp; }
                if (t2 > t3) { int tmp = t2; t2 = t3; t3 = tmp; }
            }

            pdly.T = Math.Min(t0, pdly.D0);
            pdly.T1 = Math.Min(t1, pdly.D0);
            pdly.T2 = Math.Min(t2, pdly.D0);
            pdly.T3 = Math.Min(t3, pdly.D0);
        }

        internal static void DlyChangeVal(Dly pdly, int t) => pdly.T = Math.Min(t, pdly.D0);
    }
}
