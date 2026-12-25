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
    internal sealed class Flt
    {
        public bool Used;

        public readonly int[] B = new int[FltType.MaxOrder + 1];
        public readonly int[] A = new int[FltType.MaxOrder + 1];
        public readonly int[] W = new int[FltType.MaxOrder + 1];

        public int L;
        public int M;
        public int N;

        public Flt Pf1;
        public Flt Pf2;
        public Flt Pf3;

        public void Clear()
        {
            Used = false;
            Array.Clear(B, 0, B.Length);
            Array.Clear(A, 0, A.Length);
            Array.Clear(W, 0, W.Length);
            L = 0;
            M = 0;
            N = 0;
            Pf1 = null;
            Pf2 = null;
            Pf3 = null;
        }
    }

    internal partial class DspEngine
    {
        private readonly Flt[] _flts = new Flt[DspLimits.Filters];

        private void FltInitAll()
        {
            for (int i = 0; i < _flts.Length; i++)
            {
                if (_flts[i] == null) _flts[i] = new Flt();
                _flts[i].Clear();
            }
        }

        private void FltFree(Flt pf)
        {
            if (pf == null) return;

            pf.Pf1?.Clear();
            pf.Pf2?.Clear();
            pf.Pf3?.Clear();
            pf.Clear();
        }

        private void FltFreeAll()
        {
            for (int i = 0; i < _flts.Length; i++)
                FltFree(_flts[i]);
        }

        private Flt FltAlloc(int n, int m, int l, int[] a, int[] b, float gain)
        {
            for (int i = 0; i < _flts.Length; i++)
            {
                if (_flts[i].Used) continue;

                Flt pf = _flts[i];

                pf.M = m;
                pf.L = l;
                pf.N = n;

                for (int j = 0; j <= m; j++)
                    pf.A[j] = a[j];

                for (int j = 0; j <= l; j++)
                    pf.B[j] = (int)(b[j] * gain);

                pf.Pf1 = null;
                pf.Pf2 = null;
                pf.Pf3 = null;
                pf.Used = true;
                return pf;
            }

            Log.Warn("[SourceDsp] ran out of filter slots");
            return null;
        }

        internal static void FltDesign3dbIir(float cutoff, int ftype, out int m, out int l, int[] a, int[] b)
        {
            double wc = 2.0 * Math.PI * cutoff / DspMath.SoundDmaSpeed;

            double oc = Math.Tan(wc / 2.0);

            double fa = (1.0 - oc) / (1.0 + oc);
            double fb = (1.0 - fa) / 2.0;

            if (ftype == FltType.HighPass)
                fb = (1.0 + fa) / 2.0;

            a[0] = 0;
            a[1] = (int)(-fa * DspMath.PMAX);
            b[0] = (int)(fb * DspMath.PMAX);
            b[1] = b[0];

            if (ftype == FltType.HighPass)
                b[1] = -b[1];

            m = 1;
            l = 1;
        }

        private static readonly PrmRange[] FltRng =
        {
            new PrmRange(0, FltType.Max),
            new PrmRange(10, 22050),
            new PrmRange(0, 11025),
            new PrmRange(0, Quality.Max),
            new PrmRange(0.0f, 10.0f),
        };

        private Flt FltParams(Prc pprc)
        {
            float qual = pprc.Prm[FltParam.Quality];
            float cutoff = pprc.Prm[FltParam.Cutoff];
            float ftype = pprc.Prm[FltParam.FType];
            float qwidth = pprc.Prm[FltParam.QWidth];
            float gain = pprc.Prm[FltParam.Gain];

            int[] b = _fltScratchB;
            int[] bScaled = _fltScratchBScaled;
            int[] a = _fltScratchA;
            int[] bBp = _fltScratchBBp;
            int[] bBpScaled = _fltScratchBBpScaled;
            int[] aBp = _fltScratchABp;

            Array.Clear(b, 0, b.Length);
            Array.Clear(bScaled, 0, bScaled.Length);
            Array.Clear(a, 0, a.Length);
            Array.Clear(bBp, 0, bBp.Length);
            Array.Clear(bBpScaled, 0, bBpScaled.Length);
            Array.Clear(aBp, 0, aBp.Length);

            int mBp = 0, lBp = 0;

            bool bpass = qwidth > 0.0f;

            if (bpass)
                ftype = FltType.LowPass;

            if (bpass)
            {
                FltDesign3dbIir(cutoff, FltType.HighPass, out mBp, out lBp, aBp, bBp);
                mBp = DspMath.ClampI(mBp, 1, FltType.MaxOrder);
                lBp = DspMath.ClampI(lBp, 1, FltType.MaxOrder);
                cutoff += qwidth;
            }

            FltDesign3dbIir(cutoff, (int)ftype, out int m, out int l, a, b);

            m = DspMath.ClampI(m, 1, FltType.MaxOrder);
            l = DspMath.ClampI(l, 1, FltType.MaxOrder);

            int n = DspMath.ClampI((int)qual, 0, 3);

            if (bpass && n < 1)
                n = 1;

            for (int i = 0; i < FltType.MaxOrder; i++)
            {
                bBpScaled[i] = (int)(bBp[i] * gain);
                bScaled[i] = (int)(b[i] * gain);
            }

            Flt pf0 = bpass
                ? FltAlloc(n, mBp, lBp, aBp, bBpScaled, 1.0f)
                : FltAlloc(n, m, l, a, bScaled, 1.0f);

            if (pf0 == null)
                return null;

            Flt pf1 = null, pf2 = null, pf3 = null;

            if (n >= 3)
                pf3 = bpass ? FltAlloc(0, mBp, lBp, aBp, bBp, 1.0f) : FltAlloc(0, m, l, a, b, 1.0f);
            if (n >= 2)
                pf2 = FltAlloc(0, m, l, a, b, 1.0f);
            if (n >= 1)
                pf1 = FltAlloc(0, m, l, a, b, 1.0f);

            pf0.Pf1 = pf1;
            pf0.Pf2 = pf2;
            pf0.Pf3 = pf3;

            return pf0;
        }

        private readonly int[] _fltScratchB = new int[FltType.MaxOrder + 1];
        private readonly int[] _fltScratchBScaled = new int[FltType.MaxOrder + 1];
        private readonly int[] _fltScratchA = new int[FltType.MaxOrder + 1];
        private readonly int[] _fltScratchBBp = new int[FltType.MaxOrder + 1];
        private readonly int[] _fltScratchBBpScaled = new int[FltType.MaxOrder + 1];
        private readonly int[] _fltScratchABp = new int[FltType.MaxOrder + 1];

        private object FltVParams(Prc p)
        {
            PrcCheckParams(p, FltRng);
            return FltParams(p);
        }

        internal static int FltGetNext(Flt pf, int x)
        {
            switch (pf.N)
            {
                default:
                case 0:
                    return DspPrimitives.IirFilterUpdateOrder1(pf.A, pf.L, pf.B, pf.W, x);
                case 1:
                    {
                        Flt pf1 = pf.Pf1;
                        int y = DspPrimitives.IirFilterUpdateOrder1(pf.A, pf.L, pf.B, pf.W, x);
                        return DspPrimitives.IirFilterUpdateOrder1(pf1.A, pf1.L, pf1.B, pf1.W, y);
                    }
                case 2:
                    {
                        Flt pf1 = pf.Pf1;
                        Flt pf2 = pf.Pf2;
                        int y = DspPrimitives.IirFilterUpdateOrder1(pf.A, pf.L, pf.B, pf.W, x);
                        y = DspPrimitives.IirFilterUpdateOrder1(pf1.A, pf1.L, pf1.B, pf1.W, y);
                        return DspPrimitives.IirFilterUpdateOrder1(pf2.A, pf2.L, pf2.B, pf2.W, y);
                    }
                case 3:
                    {
                        Flt pf1 = pf.Pf1;
                        Flt pf2 = pf.Pf2;
                        Flt pf3 = pf.Pf3;
                        int y = DspPrimitives.IirFilterUpdateOrder1(pf.A, pf.L, pf.B, pf.W, x);
                        y = DspPrimitives.IirFilterUpdateOrder1(pf1.A, pf1.L, pf1.B, pf1.W, y);
                        y = DspPrimitives.IirFilterUpdateOrder1(pf2.A, pf2.L, pf2.B, pf2.W, y);
                        return DspPrimitives.IirFilterUpdateOrder1(pf3.A, pf3.L, pf3.B, pf3.W, y);
                    }
            }
        }

        private static void FltGetNextN(Flt pflt, SamplePair[] buffer, int sampleCount, int op)
        {
            switch (op)
            {
                default:
                case DspOp.Left:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = FltGetNext(pflt, buffer[i].Left);
                    return;
                case DspOp.Right:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Right = FltGetNext(pflt, buffer[i].Right);
                    return;
                case DspOp.LeftDuplicate:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = buffer[i].Right = FltGetNext(pflt, buffer[i].Left);
                    return;
            }
        }
    }
}
