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
    internal sealed class Ptc
    {
        public bool Used;

        public Dly PdlyIn;
        public Dly PdlyOut;

        public int[] Pin;
        public int[] Pout;

        public int CIn;
        public int COut;

        public int CXfade;
        public int CCut;
        public int CDuplicate;

        public int IIn;

        public PosOne Psn;

        public bool FDup;

        public float FStep;

        public void Clear()
        {
            Used = false;
            PdlyIn = null;
            PdlyOut = null;
            Pin = null;
            Pout = null;
            CIn = COut = 0;
            CXfade = CCut = CDuplicate = 0;
            IIn = 0;
            Psn = default;
            FDup = false;
            FStep = 0f;
        }
    }

    internal partial class DspEngine
    {
        private readonly Ptc[] _ptcs = new Ptc[DspLimits.Pitches];

        private void PtcInitAll()
        {
            for (int i = 0; i < _ptcs.Length; i++)
            {
                if (_ptcs[i] == null) _ptcs[i] = new Ptc();
                _ptcs[i].Clear();
            }
        }

        private void PtcFree(Ptc pptc)
        {
            if (pptc == null) return;

            DlyFree(pptc.PdlyIn);
            DlyFree(pptc.PdlyOut);
            pptc.Clear();
        }

        private void PtcFreeAll()
        {
            for (int i = 0; i < _ptcs.Length; i++)
                PtcFree(_ptcs[i]);
        }

        private Ptc PtcAlloc(float timeslice, float timexfade, float fstep)
        {
            Ptc pptc = null;

            for (int i = 0; i < _ptcs.Length; i++)
            {
                if (!_ptcs[i].Used)
                {
                    pptc = _ptcs[i];
                    pptc.Clear();
                    break;
                }
            }

            if (pptc == null)
            {
                Log.Warn("[SourceDsp] failed to allocate pitch shifter");
                return null;
            }

            float tslice = timeslice;
            float txfade = timexfade;

            float tcutdup = Math.Abs((fstep - 1.0f) * timeslice);

            tslice = Math.Max(tslice, 1.1f * tcutdup);

            txfade = Math.Min(txfade, 0.9f * tcutdup);
            txfade = Math.Min(txfade, 0.9f * (tslice - tcutdup));

            pptc.CXfade = DspMath.MsecToSamps(txfade);
            pptc.CCut = DspMath.MsecToSamps(tcutdup);
            pptc.CDuplicate = DspMath.MsecToSamps(tcutdup);

            float tout = tslice * fstep;

            int cin = DspMath.MsecToSamps(tslice);
            int cout = DspMath.MsecToSamps(tout);

            pptc.PdlyIn = DlyAlloc(cin, 0, 1, DlyType.Linear);
            pptc.PdlyOut = DlyAlloc(cout, 0, 1, DlyType.Linear);

            if (pptc.PdlyIn == null || pptc.PdlyOut == null)
            {
                PtcFree(pptc);
                Log.Warn("[SourceDsp] failed to allocate delay for pitch shifter");
                return null;
            }

            pptc.Pin = pptc.PdlyIn.W;
            pptc.Pout = pptc.PdlyOut.W;

            pptc.IIn = 0;

            pptc.Psn.Init(cout, fstep);

            pptc.FDup = fstep > 1.0f;

            pptc.CIn = cin;
            pptc.COut = cout;

            pptc.FStep = fstep;
            pptc.Used = true;

            return pptc;
        }

        private static void TimeExpand(int[] w, int[] v, int cin, int cout, int cxfade, int cduplicate)
        {
            int dd = cin - 1;
            int m = cin - cduplicate;
            int p = m - cxfade;
            int q = cin - cxfade;

            for (int i = 0; i < q; i++)
                v[i] = w[i];

            int j = p;

            for (int i = q; i <= dd; i++)
                v[i] = DspPrimitives.Xfade(w[j++], w[i], cxfade, i - q);

            j = dd + 1;

            for (int i = m; i <= dd; i++)
                v[j++] = w[i];
        }

        private static void TimeCompress(int[] w, int[] v, int cin, int cout, int cxfade, int ccut)
        {
            int dd = cin - 1;
            int m = cin - ccut;
            int p = cin - cxfade;
            int q = m - cxfade;

            for (int i = 0; i < q; i++)
                v[i] = w[i];

            int j = p;

            for (int i = q; i < m; i++)
                v[i] = DspPrimitives.Xfade(w[j++], w[i], cxfade, i - q);
        }

        internal int PtcGetNext(Ptc pptc, int x)
        {
            bool fhitend = false;

            pptc.Pin[pptc.IIn] = x;

            pptc.IIn++;

            if (pptc.IIn >= pptc.CIn)
                fhitend = true;

            int iout = pptc.Psn.GetNext();
            int xout = pptc.Pout[iout];

            if (fhitend)
            {
                pptc.IIn = 0;

                pptc.Psn.Init(pptc.COut, pptc.FStep);

                if (pptc.FDup)
                    TimeExpand(pptc.Pin, pptc.Pout, pptc.CIn, pptc.COut, pptc.CXfade, pptc.CDuplicate);
                else
                    TimeCompress(pptc.Pin, pptc.Pout, pptc.CIn, pptc.COut, pptc.CXfade, pptc.CCut);
            }

            return xout;
        }

        private void PtcGetNextN(Ptc pptc, SamplePair[] buffer, int sampleCount, int op)
        {
            switch (op)
            {
                default:
                case DspOp.Left:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = PtcGetNext(pptc, buffer[i].Left);
                    return;
                case DspOp.Right:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Right = PtcGetNext(pptc, buffer[i].Right);
                    return;
                case DspOp.LeftDuplicate:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = buffer[i].Right = PtcGetNext(pptc, buffer[i].Left);
                    return;
            }
        }

        private static readonly PrmRange[] PtcRng =
        {
            new PrmRange(0.1f, 4.0f),
            new PrmRange(20.0f, 300.0f),
            new PrmRange(1.0f, 200.0f),
        };

        private Ptc PtcParams(Prc pprc)
        {
            float pitch = pprc.Prm[PtcParam.Pitch];
            float timeslice = pprc.Prm[PtcParam.TimeSlice];
            float txfade = pprc.Prm[PtcParam.XFade];

            return PtcAlloc(timeslice, txfade, pitch);
        }

        private object PtcVParams(Prc p)
        {
            PrcCheckParams(p, PtcRng);
            return PtcParams(p);
        }

        internal static void PtcChangeVal(Ptc pptc, float fstep, float ramptime)
        {
        }

        internal static void PtcMod(Ptc pptc, float v)
        {
            float fstep = pptc.FStep;
            PtcChangeVal(pptc, fstep * (1.0f + v), 0.01f);
        }
    }
}
