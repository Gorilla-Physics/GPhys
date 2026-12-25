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
    internal sealed class Dfr
    {
        public bool Used;
        public int N;

        public readonly Dly[] Pdlys = new Dly[DspLimits.DiffusorDelays];

        public void Clear()
        {
            Used = false;
            N = 0;
            Array.Clear(Pdlys, 0, Pdlys.Length);
        }
    }

    internal partial class DspEngine
    {
        private readonly Dfr[] _dfrs = new Dfr[DspLimits.Diffusors];

        private const int DfrBaseN = 1;

        private static readonly float[] DfrDlys = { 13, 19, 26, 21, 32, 36, 38, 16, 24, 28, 41, 35, 10, 46, 50, 27 };
        private static readonly float[] DfrFbs = { 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f };

        private void DfrInitAll()
        {
            for (int i = 0; i < _dfrs.Length; i++)
            {
                if (_dfrs[i] == null) _dfrs[i] = new Dfr();
                _dfrs[i].Clear();
            }
        }

        private void DfrFree(Dfr pdfr)
        {
            if (pdfr == null) return;

            for (int i = 0; i < DspLimits.DiffusorDelays; i++)
                DlyFree(pdfr.Pdlys[i]);

            pdfr.Clear();
        }

        private void DfrFreeAll()
        {
            for (int i = 0; i < _dfrs.Length; i++)
                DfrFree(_dfrs[i]);
        }

        private Dfr DfrAlloc(int[] d, int[] a, int[] b, int n)
        {
            Dfr pdfr = null;

            for (int i = 0; i < _dfrs.Length; i++)
            {
                if (!_dfrs[i].Used)
                {
                    pdfr = _dfrs[i];
                    pdfr.Clear();
                    break;
                }
            }

            if (pdfr == null)
            {
                Log.Warn("[SourceDsp] failed to allocate diffusor");
                return null;
            }

            for (int i = 0; i < n; i++)
                pdfr.Pdlys[i] = DlyAlloc(d[i], a[i], b[i], DlyType.AllPass);

            for (int i = 0; i < n; i++)
            {
                if (pdfr.Pdlys[i] == null)
                {
                    DfrFree(pdfr);
                    Log.Warn("[SourceDsp] failed to allocate delay for diffusor");
                    return null;
                }
            }

            pdfr.Used = true;
            pdfr.N = n;

            return pdfr;
        }

        internal static int DfrGetNext(Dfr pdfr, int x)
        {
            int y = x;

            for (int i = 0; i < pdfr.N; i++)
            {
                Dly pdly = pdfr.Pdlys[i];
                y = DspPrimitives.DelayAllpass(pdly.D, pdly.T, pdly.W, ref pdly.P, pdly.A, pdly.B, y);
            }

            return y;
        }

        private static void DfrGetNextN(Dfr pdfr, SamplePair[] buffer, int sampleCount, int op)
        {
            switch (op)
            {
                default:
                case DspOp.Left:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = DfrGetNext(pdfr, buffer[i].Left);
                    return;
                case DspOp.Right:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Right = DfrGetNext(pdfr, buffer[i].Right);
                    return;
                case DspOp.LeftDuplicate:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = buffer[i].Right = DfrGetNext(pdfr, buffer[i].Left);
                    return;
            }
        }

        private static readonly PrmRange[] DfrRng =
        {
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.0f, 4.0f),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.0f, 10.0f),
        };

        private readonly int[] _dfrD = new int[DspLimits.DiffusorDelays];
        private readonly int[] _dfrA = new int[DspLimits.DiffusorDelays];
        private readonly int[] _dfrB = new int[DspLimits.DiffusorDelays];

        private Dfr DfrParams(Prc pprc)
        {
            float size = pprc.Prm[DfrParam.Size];
            float numdelays = pprc.Prm[DfrParam.NumDelays];
            float feedback = pprc.Prm[DfrParam.Feedback];
            float gain = pprc.Prm[DfrParam.Gain];

            if (gain == 0.0f)
                gain = 1.0f;

            int[] d = _dfrD;
            int[] a = _dfrA;
            int[] b = _dfrB;

            Array.Clear(d, 0, d.Length);
            Array.Clear(a, 0, a.Length);
            Array.Clear(b, 0, b.Length);

            int n = (int)DspMath.ClampF(numdelays, DfrBaseN, DspLimits.DiffusorDelays / 2);

            for (int i = 0; i < n; i++)
            {
                int s = (int)(DfrDlys[i] * size);

                d[i] = DspMath.MsecToSamps(s);

                a[i] = (int)Math.Min(0.999 * DspMath.PMAX, DfrFbs[i] * (double)DspMath.PMAX * feedback);
                b[i] = (int)(gain * DspMath.PMAX);
            }

            return DfrAlloc(d, a, b, n);
        }

        private object DfrVParams(Prc p)
        {
            PrcCheckParams(p, DfrRng);
            return DfrParams(p);
        }
    }
}
