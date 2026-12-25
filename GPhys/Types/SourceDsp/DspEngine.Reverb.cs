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
    internal sealed class Rva
    {
        public bool Used;
        public int M;
        public int FParallel;
        public Flt Pflt;

        public readonly Dly[] Pdlys = new Dly[DspLimits.ReverbDelays];
        public readonly Mdy[] Pmdlys = new Mdy[DspLimits.ReverbDelays];

        public bool FModDly;

        public void Clear()
        {
            Used = false;
            M = 0;
            FParallel = 0;
            Pflt = null;
            Array.Clear(Pdlys, 0, Pdlys.Length);
            Array.Clear(Pmdlys, 0, Pmdlys.Length);
            FModDly = false;
        }
    }

    internal partial class DspEngine
    {
        private readonly Rva[] _rvas = new Rva[DspLimits.Reverbs];

        private static readonly float[] RvaDlys = { 18, 23, 28, 33, 42, 21, 26, 36, 39, 45, 47, 30 };
        private static readonly float[] RvaFbs = { 0.9f, 0.9f, 0.9f, 0.85f, 0.8f, 0.9f, 0.9f, 0.85f, 0.8f, 0.8f, 0.8f, 0.85f };

        private const int RvaBaseM = 1;
        private const int RvaMinSeparation = 7;

        private void RvaInitAll()
        {
            for (int i = 0; i < _rvas.Length; i++)
            {
                if (_rvas[i] == null) _rvas[i] = new Rva();
                _rvas[i].Clear();
            }
        }

        private void RvaFree(Rva prva)
        {
            if (prva == null) return;

            for (int i = 0; i < DspLimits.ReverbDelays; i++)
                DlyFree(prva.Pdlys[i]);

            for (int i = 0; i < DspLimits.ReverbDelays; i++)
            {
                if (prva.Pmdlys[i] != null)
                    prva.Pmdlys[i].Pdly = null;
            }

            for (int i = 0; i < DspLimits.ReverbDelays; i++)
                MdyFree(prva.Pmdlys[i]);

            FltFree(prva.Pflt);

            prva.Clear();
        }

        private void RvaFreeAll()
        {
            for (int i = 0; i < _rvas.Length; i++)
                RvaFree(_rvas[i]);
        }

        private Rva RvaAlloc(int[] d, int[] a, int[] b, int m, Flt pflt, int fparallel, float fmoddly, float fmodrate, float ftaps)
        {
            bool btaps = ftaps > 0.0f;

            Rva prva = null;

            for (int i = 0; i < _rvas.Length; i++)
            {
                if (!_rvas[i].Used)
                {
                    prva = _rvas[i];
                    prva.Clear();
                    break;
                }
            }

            if (prva == null)
            {
                Log.Warn("[SourceDsp] failed to allocate reverb");
                return null;
            }

            Flt pflt2 = null;

            if (pflt != null && fparallel == 0)
            {
                pflt2 = FltAlloc(0, pflt.M, pflt.L, pflt.A, pflt.B, 1.0f);

                if (pflt2 == null)
                {
                    Log.Warn("[SourceDsp] failed to allocate filter for reverb");
                    return null;
                }

                pflt2.Pf1 = FltAlloc(0, pflt.M, pflt.L, pflt.A, pflt.B, 1.0f);
                pflt2.N = 1;
            }

            for (int i = 0; i < m; i++)
            {
                int dtype;

                if (pflt != null && fparallel != 0)
                    dtype = a[i] < 0 ? DlyType.FLinear : DlyType.LowPass;
                else
                    dtype = btaps ? DlyType.Plain4Tap : DlyType.Plain;

                if (dtype == DlyType.LowPass && btaps)
                    dtype = DlyType.LowPass4Tap;

                if (DlyType.HasFilter(dtype))
                    prva.Pdlys[i] = DlyAllocLp(d[i], Math.Abs(a[i]), b[i], dtype, pflt.M, pflt.L, pflt.A, pflt.B);
                else
                    prva.Pdlys[i] = DlyAlloc(d[i], Math.Abs(a[i]), b[i], dtype);

                if (DlyType.HasMultiTap(dtype) && prva.Pdlys[i] != null)
                {
                    float t1 = Math.Max(DspMath.MsecToSamps(5f), d[i] * (1.0f - ftaps * 3.141592f));
                    float t2 = Math.Max(DspMath.MsecToSamps(7f), d[i] * (1.0f - ftaps * 1.697043f));
                    float t3 = Math.Max(DspMath.MsecToSamps(10f), d[i] * (1.0f - ftaps * 0.96325f));

                    DlyChangeTaps(prva.Pdlys[i], (int)t1, (int)t2, (int)t3, d[i]);
                }
            }

            if (fmoddly > 0.0f)
            {
                for (int i = 0; i < m; i++)
                {
                    if (prva.Pdlys[i] == null) continue;

                    int dd = prva.Pdlys[i].D;

                    float modtime = dd / (float)DspMath.SoundDmaSpeed;
                    float depth = (fmoddly / 1000.0f) / modtime;
                    depth = DspMath.ClampF(depth, 0.01f, 0.99f);
                    modtime = modtime * fmodrate;

                    float ramptime = Math.Min(20.0f / 1000.0f, modtime / 2f);

                    prva.Pmdlys[i] = MdyAlloc(prva.Pdlys[i], ramptime, modtime, depth, 1.0f);
                }

                prva.FModDly = true;
            }

            for (int i = 0; i < m; i++)
            {
                if (prva.Pdlys[i] == null)
                {
                    FltFree(pflt2);
                    RvaFree(prva);
                    Log.Warn("[SourceDsp] failed to allocate delay for reverb");
                    return null;
                }
            }

            prva.Used = true;
            prva.M = m;
            prva.FParallel = fparallel;
            prva.Pflt = pflt2;
            return prva;
        }

        internal static int RvaGetNext(Rva prva, int x)
        {
            int m = prva.M;
            int y = 0;

            if (prva.FModDly)
            {
                for (int i = 0; i < m; i++)
                    y += MdyGetNext(prva.Pmdlys[i], x);
            }
            else
            {
                for (int i = 0; i < m; i++)
                    y += DlyGetNext(prva.Pdlys[i], x);
            }

            if (prva.FParallel != 0)
                return y;

            if (prva.Pflt != null)
                y = FltGetNext(prva.Pflt, y);

            return y;
        }

        private static void RvaGetNextN(Rva prva, SamplePair[] buffer, int sampleCount, int op)
        {
            switch (op)
            {
                default:
                case DspOp.Left:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = RvaGetNext(prva, buffer[i].Left);
                    return;
                case DspOp.Right:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Right = RvaGetNext(prva, buffer[i].Right);
                    return;
                case DspOp.LeftDuplicate:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = buffer[i].Right = RvaGetNext(prva, buffer[i].Left);
                    return;
            }
        }

        private static void RvaConstructDelays(float[] rgd, float[] rgf, int m, int[] d, int[] a, int[] b, float gain, float feedback)
        {
            float t;

            if (rgd[2] > rgd[1]) { t = rgd[2]; rgd[2] = rgd[1]; rgd[1] = t; t = rgf[2]; rgf[2] = rgf[1]; rgf[1] = t; }
            if (rgd[1] > rgd[0]) { t = rgd[0]; rgd[0] = rgd[1]; rgd[1] = t; t = rgf[0]; rgf[0] = rgf[1]; rgf[1] = t; }
            if (rgd[2] > rgd[1]) { t = rgd[2]; rgd[2] = rgd[1]; rgd[1] = t; t = rgf[2]; rgf[2] = rgf[1]; rgf[1] = t; }

            if (rgf[0] == 0.0f && rgf[1] == 0.0f && rgf[2] == 0.0f)
            {
                rgf[0] = rgf[1] = rgf[2] = feedback;

                rgf[0] = DlyNormalizeFeedback((int)rgd[2], rgf[2], (int)rgd[0]);
                rgf[1] = DlyNormalizeFeedback((int)rgd[2], rgf[2], (int)rgd[1]);
            }

            int dmin = (m / 3) * RvaMinSeparation;

            float d1 = rgd[1] - rgd[2];

            if (d1 <= dmin)
                rgd[1] += dmin - d1;

            float d2 = rgd[0] - rgd[1];

            if (d2 <= dmin)
                rgd[0] += dmin - d1;

            for (int i = 0; i < m; i++)
            {
                int j = i % 3;

                int dd = (int)rgd[j];
                float r = Math.Abs(rgf[j]);

                bool bpredelay = rgf[j] < 0f && i < 3;

                if (rgf[j] < 0f && !bpredelay)
                    dd = Math.Max((int)(rgd[j] / 4.0f), RvaMinSeparation);

                float dm;
                if (i < 3)
                    dm = 0.0f;
                else
                    dm = Math.Max(RvaMinSeparation * (i / 3), (i / 3) * (dd * 0.18f));

                dd += (int)dm;
                d[i] = DspMath.MsecToSamps(dd);

                a[i] = (int)Math.Min(0.999f * DspMath.PMAX, DspMath.PMAX * r);

                if (bpredelay)
                    a[i] = -a[i];

                b[i] = (int)(gain * DspMath.PMAX / m);
            }
        }

        private static readonly PrmRange[] RvaRng =
        {
            new PrmRange(0.0f, 1000.0f),
            new PrmRange(0.0f, 1000.0f),
            new PrmRange(1.0f, 12.0f),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.0f, 10.0f),
            new PrmRange(10, 22050),
            new PrmRange(0, 1),
            new PrmRange(0.0f, 50.0f),
            new PrmRange(0.0f, 10.0f),
            new PrmRange(-1000.0f, 1000.0f),
            new PrmRange(-1000.0f, 1000.0f),
            new PrmRange(-1000.0f, 1000.0f),
            new PrmRange(-1.0f, 1.0f),
            new PrmRange(-1.0f, 1.0f),
            new PrmRange(-1.0f, 1.0f),
            new PrmRange(0.0f, 0.333f),
        };

        private readonly int[] _rvaD = new int[DspLimits.ReverbDelays];
        private readonly int[] _rvaA = new int[DspLimits.ReverbDelays];
        private readonly int[] _rvaB = new int[DspLimits.ReverbDelays];
        private readonly float[] _rvaRgd = new float[3];
        private readonly float[] _rvaRgfb = new float[3];

        private Rva RvaParams(Prc pprc)
        {
            float sizeMax = pprc.Prm[RvaParam.SizeMax];
            float sizeMin = pprc.Prm[RvaParam.SizeMin];

            float numdelays = pprc.Prm[RvaParam.NumDelays];
            float feedback = pprc.Prm[RvaParam.Feedback];
            float gain = pprc.Prm[RvaParam.Gain];

            float cutoff = pprc.Prm[RvaParam.Cutoff];

            float fparallel = pprc.Prm[RvaParam.FParallel];

            float fmoddly = pprc.Prm[RvaParam.ModDly];
            float fmodrate = pprc.Prm[RvaParam.ModRate];

            float width = Math.Abs(pprc.Prm[RvaParam.Width]);
            float depth = Math.Abs(pprc.Prm[RvaParam.Depth]);
            float height = Math.Abs(pprc.Prm[RvaParam.Height]);

            float fbwidth = pprc.Prm[RvaParam.FbWidth];
            float fbdepth = pprc.Prm[RvaParam.FbDepth];
            float fbheight = pprc.Prm[RvaParam.FbHeight];

            float ftaps = pprc.Prm[RvaParam.FTaps];

            int[] d = _rvaD;
            int[] a = _rvaA;
            int[] b = _rvaB;

            Array.Clear(d, 0, d.Length);
            Array.Clear(a, 0, a.Length);
            Array.Clear(b, 0, b.Length);

            int m = (int)DspMath.ClampF(numdelays, RvaBaseM, DspLimits.ReverbDelays);

            if ((int)width != 0 || (int)height != 0 || (int)depth != 0)
            {
                if (m < 3) m = 3;
                if (m > 3 && m < 6) m = 6;
                if (m > 6 && m < 9) m = 9;
                if (m > 9) m = 12;

                _rvaRgd[0] = width; _rvaRgfb[0] = fbwidth;
                _rvaRgd[1] = depth; _rvaRgfb[1] = fbdepth;
                _rvaRgd[2] = height; _rvaRgfb[2] = fbheight;

                RvaConstructDelays(_rvaRgd, _rvaRgfb, m, d, a, b, gain, feedback);
            }
            else
            {
                for (int i = 0; i < m; i++)
                {
                    d[i] = DspMath.MsecToSamps(sizeMin + (int)(((sizeMax - sizeMin) / m) * i));

                    if (i == 0)
                    {
                        a[i] = (int)Math.Min(0.999f * DspMath.PMAX, DspMath.PMAX * feedback);
                    }
                    else
                    {
                        a[i] = (int)Math.Min(0.999f * DspMath.PMAX,
                            DspMath.PMAX * DlyNormalizeFeedback(d[0], feedback, d[i]));
                    }

                    b[i] = (int)(gain * DspMath.PMAX / m);
                }
            }

            Flt pflt = null;

            if (cutoff != 0f)
            {
                Prc prcf = _scratchPrc;
                prcf.Reset();
                prcf.Prm[FltParam.Quality] = Quality.Lo;
                prcf.Prm[FltParam.Cutoff] = cutoff;
                prcf.Prm[FltParam.FType] = FltType.LowPass;
                prcf.Prm[FltParam.QWidth] = 0;
                prcf.Prm[FltParam.Gain] = 1.0f;

                pflt = FltParams(prcf);
            }

            Rva prva = RvaAlloc(d, a, b, m, pflt, (int)fparallel, fmoddly, fmodrate, ftaps);

            FltFree(pflt);

            return prva;
        }

        private object RvaVParams(Prc p)
        {
            PrcCheckParams(p, RvaRng);
            return RvaParams(p);
        }
    }
}
