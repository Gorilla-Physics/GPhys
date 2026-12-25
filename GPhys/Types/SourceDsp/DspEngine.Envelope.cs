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
    internal sealed class Env
    {
        public bool Used;

        public bool HitEnd;
        public bool FExp;

        public int IEnv;
        public readonly Rmp[] Rmps = new Rmp[EnvType.Ramps];

        public void Clear()
        {
            Used = false;
            HitEnd = false;
            FExp = false;
            IEnv = 0;
            for (int i = 0; i < Rmps.Length; i++)
                Rmps[i] = default;
        }
    }

    internal sealed class Efo
    {
        public bool Used;

        public int XOut;

        public bool BGate;
        public bool BGateOn;
        public bool BExp;

        public int Thresh;
        public int ThreshOff;

        public float AttackTime;
        public float DecayTime;

        public Rmp RmpAttack;
        public Rmp RmpDecay;

        public void Clear()
        {
            Used = false;
            XOut = 0;
            BGate = false;
            BGateOn = false;
            BExp = false;
            Thresh = 0;
            ThreshOff = 0;
            AttackTime = 0f;
            DecayTime = 0f;
            RmpAttack = default;
            RmpDecay = default;
        }
    }

    internal sealed class Amp
    {
        public bool Used;

        public int Gain;
        public int GainMax;
        public int DistMix;
        public int VFeed;
        public int VThresh;

        public bool Changing;
        public float RampTime;
        public int MTime;
        public int MTimeCur;
        public int Depth;
        public bool BRand;
        public Rmp RmpInterp;

        public void Clear()
        {
            Used = false;
            Gain = 0;
            GainMax = 0;
            DistMix = 0;
            VFeed = 0;
            VThresh = 0;
            Changing = false;
            RampTime = 0f;
            MTime = 0;
            MTimeCur = 0;
            Depth = 0;
            BRand = false;
            RmpInterp = default;
        }
    }

    internal partial class DspEngine
    {
        private readonly Env[] _envs = new Env[DspLimits.Envelopes];
        private readonly Efo[] _efos = new Efo[DspLimits.Gates];
        private readonly Amp[] _amps = new Amp[DspLimits.Amps];

        private const int EfoHystAmp = 1000;
        private const int CefoBits = 11;
        private const int AmpSlew = 10;

        private void EnvInitAll()
        {
            for (int i = 0; i < _envs.Length; i++)
            {
                if (_envs[i] == null) _envs[i] = new Env();
                _envs[i].Clear();
            }
        }

        private void EnvFree(Env penv) => penv?.Clear();

        private void EnvFreeAll()
        {
            for (int i = 0; i < _envs.Length; i++)
                EnvFree(_envs[i]);
        }

        private Env EnvAlloc(int type, float famp1, float famp2, float famp3,
                             float attack, float decay, float sustain, float release, bool fexp)
        {
            for (int i = 0; i < _envs.Length; i++)
            {
                if (_envs[i].Used) continue;

                int amp1 = (int)(famp1 * (1 << EnvType.Bits));
                int amp2 = (int)(famp2 * (1 << EnvType.Bits));
                int amp3 = (int)(famp3 * (1 << EnvType.Bits));

                Env penv = _envs[i];
                penv.Clear();

                penv.Rmps[0].Init(attack, 0, amp1, true);
                penv.Rmps[1].Init(decay, amp1, amp2, true);
                penv.Rmps[2].Init(sustain, amp2, amp3, true);
                penv.Rmps[3].Init(release, amp3, 0, true);

                penv.IEnv = 0;
                penv.Used = true;
                penv.HitEnd = false;
                penv.FExp = fexp;
                return penv;
            }

            Log.Warn("[SourceDsp] failed to allocate envelope");
            return null;
        }

        internal static int EnvGetNext(Env penv, int x)
        {
            if (!penv.HitEnd)
            {
                int i = penv.IEnv;
                int y = penv.Rmps[i].GetNext();

                if (penv.Rmps[i].HitEnd)
                    i++;

                penv.IEnv = i;

                if (i > 3)
                    penv.HitEnd = true;

                if (penv.FExp)
                    return (((x * y) >> EnvType.Bits) * y) >> EnvType.Bits;

                return (x * y) >> EnvType.Bits;
            }

            return 0;
        }

        private static void EnvGetNextN(Env penv, SamplePair[] buffer, int sampleCount, int op)
        {
            switch (op)
            {
                default:
                case DspOp.Left:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = EnvGetNext(penv, buffer[i].Left);
                    return;
                case DspOp.Right:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Right = EnvGetNext(penv, buffer[i].Right);
                    return;
                case DspOp.LeftDuplicate:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = buffer[i].Right = EnvGetNext(penv, buffer[i].Left);
                    return;
            }
        }

        private static readonly PrmRange[] EnvRng =
        {
            new PrmRange(0.0f, EnvType.Max),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.0f, 20000.0f),
            new PrmRange(0.0f, 20000.0f),
            new PrmRange(0.0f, 20000.0f),
            new PrmRange(0.0f, 20000.0f),
            new PrmRange(0.0f, 1.0f),
        };

        private Env EnvParams(Prc pprc)
        {
            float type = pprc.Prm[EnvParam.Type];
            float amp1 = pprc.Prm[EnvParam.Amp1];
            float amp2 = pprc.Prm[EnvParam.Amp2];
            float amp3 = pprc.Prm[EnvParam.Amp3];
            float attack = pprc.Prm[EnvParam.Attack] / 1000.0f;
            float decay = pprc.Prm[EnvParam.Decay] / 1000.0f;
            float sustain = pprc.Prm[EnvParam.Sustain] / 1000.0f;
            float release = pprc.Prm[EnvParam.Release] / 1000.0f;
            float fexp = pprc.Prm[EnvParam.FExp];

            bool bexp = fexp > 0.0f;

            return EnvAlloc((int)type, amp1, amp2, amp3, attack, decay, sustain, release, bexp);
        }

        private object EnvVParams(Prc p)
        {
            PrcCheckParams(p, EnvRng);
            return EnvParams(p);
        }

        private void EfoInitAll()
        {
            for (int i = 0; i < _efos.Length; i++)
            {
                if (_efos[i] == null) _efos[i] = new Efo();
                _efos[i].Clear();
            }
        }

        private void EfoFree(Efo pefo) => pefo?.Clear();

        private void EfoFreeAll()
        {
            for (int i = 0; i < _efos.Length; i++)
                EfoFree(_efos[i]);
        }

        internal static bool EfoGateOff(Efo pefo) => !pefo.BGateOn && pefo.RmpDecay.HitEnd;

        private Efo EfoAlloc(float threshold, float attackSec, float decaySec, bool bexp)
        {
            for (int i = 0; i < _efos.Length; i++)
            {
                if (_efos[i].Used) continue;

                Efo pefo = _efos[i];
                pefo.Clear();

                pefo.XOut = 0;
                pefo.Used = true;

                pefo.BGate = threshold > 0.0f;

                if (pefo.BGate)
                {
                    pefo.AttackTime = attackSec;
                    pefo.DecayTime = decaySec;

                    pefo.RmpAttack.Init(attackSec, 0, DspMath.PMAX, false);
                    pefo.RmpDecay.Init(decaySec, DspMath.PMAX, 0, false);
                    pefo.RmpAttack.SetEnd();
                    pefo.RmpDecay.SetEnd();

                    pefo.Thresh = (int)threshold;
                    pefo.ThreshOff = Math.Max(1, (int)threshold - EfoHystAmp);
                    pefo.BGateOn = false;
                    pefo.BExp = bexp;
                }

                return pefo;
            }

            Log.Warn("[SourceDsp] failed to allocate envelope follower");
            return null;
        }

        internal static int EfoGetNext(Efo pefo, int x)
        {
            int r;
            int xa = Math.Abs(x);

            int xdif = pefo.XOut - xa;

            pefo.XOut = xa + (((xdif << CefoBits) - xdif) >> CefoBits);

            if (pefo.BGate)
            {
                bool bgateonPrev = pefo.BGateOn;

                if (bgateonPrev)
                    pefo.BGateOn = pefo.XOut >= pefo.ThreshOff;
                else
                    pefo.BGateOn = pefo.XOut >= pefo.Thresh;

                if (pefo.BGateOn)
                {
                    if (bgateonPrev && pefo.RmpAttack.HitEnd)
                        return x;

                    if (!bgateonPrev)
                    {
                        r = pefo.RmpDecay.HitEnd ? 0 : pefo.RmpDecay.GetNext();
                        pefo.RmpDecay.SetEnd();

                        pefo.RmpAttack.Init(pefo.AttackTime, r, DspMath.PMAX, false);

                        return (x * r) >> DspMath.PBITS;
                    }

                    if (!pefo.RmpAttack.HitEnd)
                    {
                        r = pefo.RmpAttack.GetNext();
                        return (x * r) >> DspMath.PBITS;
                    }
                }
                else
                {
                    if (!bgateonPrev && pefo.RmpDecay.HitEnd)
                        return 0;

                    if (bgateonPrev)
                    {
                        r = pefo.RmpAttack.HitEnd ? DspMath.PMAX : pefo.RmpAttack.GetNext();
                        pefo.RmpAttack.SetEnd();

                        pefo.RmpDecay.Init(pefo.DecayTime, r, 0, false);

                        if (pefo.BExp)
                            return (((x * r) >> DspMath.PBITS) * r) >> DspMath.PBITS;

                        return (x * r) >> DspMath.PBITS;
                    }

                    if (!pefo.RmpDecay.HitEnd)
                    {
                        r = pefo.RmpDecay.GetNext();

                        if (pefo.BExp)
                            return (((x * r) >> DspMath.PBITS) * r) >> DspMath.PBITS;

                        return (x * r) >> DspMath.PBITS;
                    }
                }

                return x;
            }

            return pefo.XOut;
        }

        private static void EfoGetNextN(Efo pefo, SamplePair[] buffer, int sampleCount, int op)
        {
            switch (op)
            {
                default:
                case DspOp.Left:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = EfoGetNext(pefo, buffer[i].Left);
                    return;
                case DspOp.Right:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Right = EfoGetNext(pefo, buffer[i].Right);
                    return;
                case DspOp.LeftDuplicate:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = buffer[i].Right = EfoGetNext(pefo, buffer[i].Left);
                    return;
            }
        }

        private static readonly PrmRange[] EfoRng =
        {
            new PrmRange(-140.0f, 0.0f),
            new PrmRange(0.0f, 20000.0f),
            new PrmRange(0.0f, 20000.0f),
            new PrmRange(0.0f, 1.0f),
        };

        private Efo EfoParams(Prc pprc)
        {
            float threshold = DspMath.GainToAmplitude(DspMath.DbToGain(pprc.Prm[EfoParam.Threshold]));
            float attack = pprc.Prm[EfoParam.Attack] / 1000.0f;
            float decay = pprc.Prm[EfoParam.Decay] / 1000.0f;
            float fexp = pprc.Prm[EfoParam.Exp];

            if (pprc.Prm[EfoParam.Threshold] == 0.0f)
                threshold = 0.0f;

            bool bexp = fexp > 0.0f;

            return EfoAlloc(threshold, attack, decay, bexp);
        }

        private object EfoVParams(Prc p)
        {
            PrcCheckParams(p, EfoRng);
            return EfoParams(p);
        }

        private void AmpInitAll()
        {
            for (int i = 0; i < _amps.Length; i++)
            {
                if (_amps[i] == null) _amps[i] = new Amp();
                _amps[i].Clear();
            }
        }

        private void AmpFree(Amp pamp) => pamp?.Clear();

        private void AmpFreeAll()
        {
            for (int i = 0; i < _amps.Length; i++)
                AmpFree(_amps[i]);
        }

        private Amp AmpAlloc(float gain, float vthresh, float distmix, float vfeed,
                             float ramptime, float modtime, float depth, bool brand)
        {
            Amp pamp = null;

            for (int i = 0; i < _amps.Length; i++)
            {
                if (!_amps[i].Used)
                {
                    pamp = _amps[i];
                    pamp.Clear();
                    break;
                }
            }

            if (pamp == null)
            {
                Log.Warn("[SourceDsp] failed to allocate amp");
                return null;
            }

            pamp.Used = true;

            pamp.Gain = (int)(gain * DspMath.PMAX);
            pamp.GainMax = (int)(gain * DspMath.PMAX);
            pamp.DistMix = (int)(distmix * DspMath.PMAX);
            pamp.VFeed = (int)(vfeed * DspMath.PMAX);
            pamp.VThresh = (int)(vthresh * 32767.0f);

            pamp.RampTime = ramptime;
            pamp.MTime = DspMath.SecToSamps(modtime);
            pamp.MTimeCur = pamp.MTime;
            pamp.Depth = (int)(depth * DspMath.PMAX);
            pamp.BRand = brand;

            return pamp;
        }

        internal static int AmpGetNext(Amp pamp, int x)
        {
            int y = x;

            if (pamp.VThresh < DspMath.PMAX && pamp.DistMix != 0)
            {
                int vthresh = pamp.VThresh;

                int d = y > vthresh ? vthresh : (y < -vthresh ? -vthresh : y);

                if (pamp.DistMix < DspMath.PMAX)
                    y = y + (((d - y) * pamp.DistMix) >> DspMath.PBITS);
                else
                    y = d;
            }

            int xout = (y * pamp.Gain) >> DspMath.PBITS;

            if (!pamp.Changing && pamp.MTime == 0)
                return xout;

            if (pamp.Changing)
            {
                pamp.Gain = pamp.RmpInterp.GetNext();

                if (pamp.RmpInterp.HitEnd)
                    pamp.Changing = false;
            }

            if (pamp.MTime != 0)
            {
                int cur = pamp.MTimeCur--;

                if (cur == 0)
                {
                    pamp.MTimeCur = pamp.MTime;

                    int g2 = pamp.GainMax;

                    int g1 = pamp.GainMax - ((pamp.GainMax * pamp.Depth) >> DspMath.PBITS);

                    int gainNew;

                    if (pamp.BRand)
                        gainNew = DspRandom.Int(Math.Min(g1, g2), Math.Max(g1, g2));
                    else
                        gainNew = pamp.Gain == g1 ? g2 : g1;

                    pamp.Changing = true;

                    pamp.RmpInterp.Init(pamp.RampTime, pamp.Gain, gainNew, false);
                }
            }

            return xout;
        }

        private static void AmpGetNextN(Amp pamp, SamplePair[] buffer, int sampleCount, int op)
        {
            switch (op)
            {
                default:
                case DspOp.Left:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = AmpGetNext(pamp, buffer[i].Left);
                    return;
                case DspOp.Right:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Right = AmpGetNext(pamp, buffer[i].Right);
                    return;
                case DspOp.LeftDuplicate:
                    for (int i = 0; i < sampleCount; i++)
                        buffer[i].Left = buffer[i].Right = AmpGetNext(pamp, buffer[i].Left);
                    return;
            }
        }

        private static readonly PrmRange[] AmpRng =
        {
            new PrmRange(0.0f, 1000.0f),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.0f, 200.0f),
            new PrmRange(0.0f, 1.0f),
            new PrmRange(0.01f, 100.0f),
            new PrmRange(0.0f, 1.0f),
        };

        private Amp AmpParams(Prc pprc)
        {
            float ramptime = 0.0f;
            float modtime = 0.0f;
            float depth = 0.0f;
            float rand = pprc.Prm[AmpParam.Rand];

            if (pprc.Prm[AmpParam.ModRate] > 0.0f)
            {
                ramptime = pprc.Prm[AmpParam.ModGlide] / 1000.0f;
                modtime = 1.0f / Math.Max(pprc.Prm[AmpParam.ModRate], 0.01f);
                depth = pprc.Prm[AmpParam.ModDepth];
            }

            bool brand = rand > 0.0f;

            return AmpAlloc(pprc.Prm[AmpParam.Gain], pprc.Prm[AmpParam.VThresh], pprc.Prm[AmpParam.DistMix],
                            pprc.Prm[AmpParam.VFeed], ramptime, modtime, depth, brand);
        }

        private object AmpVParams(Prc p)
        {
            PrcCheckParams(p, AmpRng);
            return AmpParams(p);
        }
    }
}
