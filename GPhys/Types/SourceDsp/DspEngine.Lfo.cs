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
    internal sealed class Lfo
    {
        public bool Used;

        public int[] W;
        public int D;

        public int Gain;

        public float F;

        public Pos Pos;
        public PosOne Pos1;

        public int FOneShot;

        public void Clear()
        {
            Used = false;
            W = null;
            D = 0;
            Gain = 0;
            F = 0f;
            Pos = default;
            Pos1 = default;
            FOneShot = 0;
        }
    }

    internal sealed class Crs
    {
        public bool Used;

        public Mdy Pmdy;
        public Lfo Plfo;

        public int LfoPrev;

        public void Clear()
        {
            Used = false;
            Pmdy = null;
            Plfo = null;
            LfoPrev = 0;
        }
    }

    internal partial class DspEngine
    {
        private readonly int[][] _lfoWavs = new int[LfoType.Count][];

        private readonly Lfo[] _lfos = new Lfo[DspLimits.Lfos];
        private readonly Crs[] _crss = new Crs[DspLimits.Choruses];

        private const int CrsDelayMax = 100;
        private const int CrsRampTime = 5;

        private static void LfoWavFill(int[] w, int count, int type)
        {
            int i, x;

            switch (type)
            {
                default:
                case LfoType.Sin:
                    for (i = 0; i < count; i++)
                    {
                        x = (int)(LfoType.Amp * (float)Math.Sin((2.0 * Math.PI * i / count) + (Math.PI * 1.5)));
                        w[i] = (x + LfoType.Amp) / 2;
                    }
                    break;

                case LfoType.Tri:
                    for (i = 0; i < count; i++)
                    {
                        w[i] = (int)((float)(2 * LfoType.Amp * i) / count);

                        if (i > count / 2)
                            w[i] = (int)((float)(2 * LfoType.Amp) - (float)(2 * LfoType.Amp * i) / count);
                    }
                    break;

                case LfoType.Sqr:
                    for (i = 0; i < count; i++)
                        w[i] = i > count / 2 ? 0 : LfoType.Amp;
                    break;

                case LfoType.Saw:
                    for (i = 0; i < count; i++)
                        w[i] = (int)((float)LfoType.Amp * i / count);
                    break;

                case LfoType.Rnd:
                    for (i = 0; i < count; i++)
                        w[i] = DspRandom.Int(0, LfoType.Amp);
                    break;

                case LfoType.LogIn:
                    for (i = 0; i < count; i++)
                        w[i] = (int)(LfoType.Amp * (float)Math.Pow((float)i / count, 2));
                    break;

                case LfoType.LogOut:
                    for (i = 0; i < count; i++)
                        w[i] = (int)(LfoType.Amp * (float)Math.Pow(1.0 - ((float)i / count), 2));
                    break;

                case LfoType.LinIn:
                    for (i = 0; i < count; i++)
                        w[i] = (int)((float)LfoType.Amp * i / count);
                    break;

                case LfoType.LinOut:
                    for (i = 0; i < count; i++)
                        w[i] = LfoType.Amp - (int)((float)LfoType.Amp * i / count);
                    break;
            }
        }

        private void LfoWavInitAll()
        {
            for (int i = 0; i < LfoType.Count; i++)
            {
                if (_lfoWavs[i] == null)
                    _lfoWavs[i] = new int[LfoType.Samples + 1];
                else
                    Array.Clear(_lfoWavs[i], 0, _lfoWavs[i].Length);

                LfoWavFill(_lfoWavs[i], LfoType.Samples, i);
            }
        }

        private void LfoInitAll()
        {
            for (int i = 0; i < _lfos.Length; i++)
            {
                if (_lfos[i] == null) _lfos[i] = new Lfo();
                _lfos[i].Clear();
            }
        }

        private void LfoFree(Lfo plfo) => plfo?.Clear();

        private void LfoFreeAll()
        {
            for (int i = 0; i < _lfos.Length; i++)
                LfoFree(_lfos[i]);
        }

        internal static float LfoHzToStep(float freqHz)
        {
            float lfoHz = (float)DspMath.SoundDmaSpeed / LfoType.Samples;
            return freqHz / lfoHz;
        }

        private Lfo LfoAlloc(int wtype, float freqHz, bool foneshot, float gain)
        {
            int type = Math.Min(LfoType.Count - 1, wtype);

            if (type < 0) type = 0;

            for (int i = 0; i < _lfos.Length; i++)
            {
                if (_lfos[i].Used) continue;

                Lfo plfo = _lfos[i];
                plfo.Clear();

                plfo.Used = true;
                plfo.W = _lfoWavs[type];
                plfo.D = LfoType.Samples;
                plfo.F = freqHz;
                plfo.FOneShot = foneshot ? 1 : 0;
                plfo.Gain = (int)(gain * DspMath.PMAX);

                float lfostep = LfoHzToStep(freqHz);

                if (!foneshot)
                    plfo.Pos.Init(plfo.D, lfostep);
                else
                    plfo.Pos1.Init(plfo.D, lfostep);

                return plfo;
            }

            Log.Warn("[SourceDsp] failed to allocate LFO");
            return null;
        }

        internal static int LfoGetNext(Lfo plfo, int x)
        {
            int i = plfo.FOneShot == 0 ? plfo.Pos.GetNext() : plfo.Pos1.GetNext();

            if (plfo.Gain == DspMath.PMAX)
                return plfo.W[i];

            return (plfo.W[i] * plfo.Gain) >> DspMath.PBITS;
        }

        private static void LfoGetNextN(Lfo plfo, SamplePair[] buffer, int sampleCount, int op)
        {
            switch (op)
            {
                default:
                case DspOp.Left:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = LfoGetNext(plfo, buffer[i].Left);
                    return;
                case DspOp.Right:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Right = LfoGetNext(plfo, buffer[i].Right);
                    return;
                case DspOp.LeftDuplicate:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = buffer[i].Right = LfoGetNext(plfo, buffer[i].Left);
                    return;
            }
        }

        private static readonly PrmRange[] LfoRng =
        {
            new PrmRange(0.0f, LfoType.Max),
            new PrmRange(0.0f, 16000.0f),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.0f, 10.0f),
        };

        private Lfo LfoParams(Prc pprc)
        {
            bool foneshot = pprc.Prm[LfoParam.FOneShot] > 0;
            float gain = pprc.Prm[LfoParam.Gain];

            return LfoAlloc((int)pprc.Prm[LfoParam.Wav], pprc.Prm[LfoParam.Rate], foneshot, gain);
        }

        internal static void LfoChangeVal(Lfo plfo, float fhz)
        {
            float fstep = LfoHzToStep(fhz);

            if (plfo.FOneShot != 0)
                plfo.Pos.ChangeVal(fstep);
            else
                plfo.Pos1.P.ChangeVal(fstep);
        }

        private object LfoVParams(Prc p)
        {
            PrcCheckParams(p, LfoRng);
            return LfoParams(p);
        }

        internal static void LfoMod(Lfo plfo, float v)
        {
            float fhz = plfo.F;
            LfoChangeVal(plfo, fhz * (1.0f + v));
        }

        private void CrsInitAll()
        {
            for (int i = 0; i < _crss.Length; i++)
            {
                if (_crss[i] == null) _crss[i] = new Crs();
                _crss[i].Clear();
            }
        }

        private void CrsFree(Crs pcrs)
        {
            if (pcrs == null) return;

            MdyFree(pcrs.Pmdy);
            LfoFree(pcrs.Plfo);
            pcrs.Clear();
        }

        private void CrsFreeAll()
        {
            for (int i = 0; i < _crss.Length; i++)
                CrsFree(_crss[i]);
        }

        private Crs CrsAlloc(int lfotype, float fHz, float fdepth, float mix)
        {
            Crs pcrs = null;

            for (int i = 0; i < _crss.Length; i++)
            {
                if (!_crss[i].Used)
                {
                    pcrs = _crss[i];
                    pcrs.Clear();
                    break;
                }
            }

            if (pcrs == null)
            {
                Log.Warn("[SourceDsp] failed to allocate chorus");
                return null;
            }

            int d = (int)(fdepth * DspMath.MsecToSamps(CrsDelayMax));

            float ramptime = CrsRampTime / 1000.0f;

            Dly pdly = DlyAlloc(d, 0, 1, DlyType.Linear);

            Mdy pmdy = MdyAlloc(pdly, ramptime, 0.0f, 0.0f, mix);

            Lfo plfo = LfoAlloc(lfotype, fHz, false, 1.0f);

            if (plfo == null || pmdy == null)
            {
                LfoFree(plfo);
                MdyFree(pmdy);
                Log.Warn("[SourceDsp] failed to allocate lfo or mod delay for chorus");
                return null;
            }

            pcrs.Pmdy = pmdy;
            pcrs.Plfo = plfo;
            pcrs.Used = true;

            return pcrs;
        }

        internal static int CrsGetNext(Crs pcrs, int x)
        {
            int y = MdyGetNext(pcrs.Pmdy, x);

            int l = LfoGetNext(pcrs.Plfo, x);

            if (l != pcrs.LfoPrev)
            {
                int d = pcrs.Pmdy.Pdly.D0;

                if (l < 0)
                    l = 0;

                int tap = d - ((l * d) >> LfoType.Bits);

                MdyChangeVal(pcrs.Pmdy, tap);

                pcrs.LfoPrev = l;
            }

            return y;
        }

        private static void CrsGetNextN(Crs pcrs, SamplePair[] buffer, int sampleCount, int op)
        {
            switch (op)
            {
                default:
                case DspOp.Left:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = CrsGetNext(pcrs, buffer[i].Left);
                    return;
                case DspOp.Right:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Right = CrsGetNext(pcrs, buffer[i].Right);
                    return;
                case DspOp.LeftDuplicate:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = buffer[i].Right = CrsGetNext(pcrs, buffer[i].Left);
                    return;
            }
        }

        private static readonly PrmRange[] CrsRng =
        {
            new PrmRange(0, LfoType.Max),
            new PrmRange(0.0f, 1000.0f),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.0f, 1.0f),
        };

        private Crs CrsParams(Prc pprc)
        {
            return CrsAlloc((int)pprc.Prm[CrsParam.LfoType], pprc.Prm[CrsParam.Rate],
                            pprc.Prm[CrsParam.Depth], pprc.Prm[CrsParam.Mix]);
        }

        private object CrsVParams(Prc p)
        {
            PrcCheckParams(p, CrsRng);
            return CrsParams(p);
        }
    }
}
