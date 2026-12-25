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
    internal sealed class Dsp
    {
        public bool Used;
        public bool Enabled;
        public int CChan;

        public readonly Pset[] Ppset = new Pset[DspLimits.DspChanMax];
        public int Ipset;

        public readonly Pset[] PpsetPrev = new Pset[DspLimits.DspChanMax];
        public int IpsetPrev;

        public float Xfade;
        public float XfadeDefault;
        public bool BExpFade;

        public int IpsetSavOneShot;

        public Rmp Xramp;

        public void Clear()
        {
            Used = false;
            Enabled = false;
            CChan = 0;
            Array.Clear(Ppset, 0, Ppset.Length);
            Ipset = 0;
            Array.Clear(PpsetPrev, 0, PpsetPrev.Length);
            IpsetPrev = 0;
            Xfade = 0f;
            XfadeDefault = 0f;
            BExpFade = false;
            IpsetSavOneShot = 0;
            Xramp = default;
        }
    }

    internal partial class DspEngine
    {
        private readonly Dsp[] _dsps = new Dsp[DspLimits.Dsps];

        internal int CancelOldPresetAfterMs = 1000;

        internal bool DspOff;

        internal bool Initialised { get; private set; }

        internal DspEngine()
        {
            for (int i = 0; i < _dsps.Length; i++)
                _dsps[i] = new Dsp();
        }

        internal Dsp GetDsp(int idsp)
        {
            if (idsp < 0 || idsp >= DspLimits.Dsps)
                return null;

            return _dsps[idsp];
        }

        internal bool InitAll(bool bLoadPresetFile)
        {
            bool ok = true;

            if (bLoadPresetFile)
                ok = LoadPresetFile();

            FltInitAll();
            DlyInitAll();
            RvaInitAll();
            LfoWavInitAll();
            LfoInitAll();

            CrsInitAll();
            PtcInitAll();
            EnvInitAll();
            EfoInitAll();
            MdyInitAll();
            AmpInitAll();
            DfrInitAll();

            PsetInitAll();

            for (int idsp = 0; idsp < DspLimits.Dsps; idsp++)
                DspInit(idsp);

            Initialised = ok;
            return ok;
        }

        internal void FreeAll()
        {
            for (int idsp = 0; idsp < DspLimits.Dsps; idsp++)
                DspFree(idsp);

            AmpFreeAll();
            MdyFreeAll();
            EfoFreeAll();
            EnvFreeAll();
            PtcFreeAll();
            CrsFreeAll();
            DfrFreeAll();

            LfoFreeAll();
            RvaFreeAll();
            DlyFreeAll();
            FltFreeAll();

            PsetFreeAll();

            Initialised = false;
        }

        private void DspInit(int idsp)
        {
            if (idsp < 0 || idsp >= DspLimits.Dsps)
                return;

            _dsps[idsp].Clear();
        }

        internal void DspFree(int idsp)
        {
            if (idsp < 0 || idsp >= DspLimits.Dsps)
                return;

            Dsp pdsp = _dsps[idsp];

            for (int i = 0; i < pdsp.CChan; i++)
            {
                if (pdsp.Ppset[i] != null)
                    PsetFree(pdsp.Ppset[i]);

                if (pdsp.PpsetPrev[i] != null)
                    PsetFree(pdsp.PpsetPrev[i]);
            }

            pdsp.Clear();
        }

        internal int DspAlloc(int ipset, float xfade, int cchan)
        {
            int cchans = DspMath.ClampI(cchan, 1, DspLimits.DspChanMax);

            int idsp;

            for (idsp = 0; idsp < DspLimits.Dsps; idsp++)
            {
                if (!_dsps[idsp].Used)
                    break;
            }

            if (idsp >= DspLimits.Dsps)
                return -1;

            Dsp pdsp = _dsps[idsp];

            DspInit(idsp);

            pdsp.Used = true;
            pdsp.Enabled = true;

            pdsp.CChan = cchans;

            pdsp.Ipset = ipset;
            pdsp.IpsetPrev = 0;
            pdsp.IpsetSavOneShot = 0;

            for (int i = 0; i < pdsp.CChan; i++)
            {
                pdsp.Ppset[i] = ipset != 0 ? PsetAlloc(ipset) : null;
                pdsp.PpsetPrev[i] = null;
            }

            pdsp.Xfade = xfade / 1000.0f;
            pdsp.XfadeDefault = pdsp.Xfade;

            pdsp.Xramp.SetEnd();

            return idsp;
        }

        internal void DspChangePresetValue(int idsp, int channel, int iproc, float value)
        {
            if (idsp < 0 || idsp >= DspLimits.Dsps)
                return;

            if (channel < 0 || channel >= DspLimits.DspChanMax)
                return;

            if (iproc < 0 || iproc >= DspLimits.PresetProcs)
                return;

            Pset ppset = _dsps[idsp].Ppset[channel];

            if (ppset == null)
                return;

            PrcMod(ppset.Prcs[iproc], value);
        }

        private void DspFreePrevPreset(Dsp pdsp)
        {
            if (pdsp.IpsetPrev == 0)
                return;

            for (int i = 0; i < pdsp.CChan; i++)
            {
                if (pdsp.PpsetPrev[i] != null)
                {
                    PsetFree(pdsp.PpsetPrev[i]);
                    pdsp.PpsetPrev[i] = null;
                }
            }

            pdsp.IpsetPrev = 0;
        }

        internal float DspMixMin = 0.8f;
        internal float DspMixMax = 0.8f;
        internal float DspDbMin = 80.0f;
        internal float DspDbMixdrop = 0.5f;

        internal int IdspRoom = -1;
        internal int IdspAutomatic = -1;

        internal void ResetRoomPreset()
        {
            if (IdspRoom < 0 || IdspRoom >= _dsps.Length) return;
            DspSetPreset(IdspRoom, 0);
            Dsp room = _dsps[IdspRoom];
            room.Xramp.SetEnd();
            DspFreePrevPreset(room);
        }

        internal void DspSetPreset(int idsp, int ipsetnew)
        {
            if (idsp < 0 || idsp >= DspLimits.Dsps)
                return;

            Dsp pdsp = _dsps[idsp];

            if (ipsetnew >= CPsetTemplates || ipsetnew < 0)
                return;

            if (ipsetnew == pdsp.Ipset)
                return;

            Pset[] ppsetnew = new Pset[DspLimits.DspChanMax];

            for (int i = 0; ipsetnew != 0 && i < pdsp.CChan; i++)
            {
                ppsetnew[i] = PsetAlloc(ipsetnew);

                if (ppsetnew[i] == null)
                {
                    Log.Warn("[SourceDsp] preset " + ipsetnew + " failed to allocate");

                    for (int j = 0; j < i; j++)
                        PsetFree(ppsetnew[j]);

                    return;
                }
            }

            DspFreePrevPreset(pdsp);

            for (int i = 0; i < pdsp.CChan; i++)
            {
                pdsp.PpsetPrev[i] = pdsp.Ppset[i];
                pdsp.Ppset[i] = ppsetnew[i];
            }

            pdsp.IpsetPrev = pdsp.Ipset;
            pdsp.Ipset = ipsetnew;

            if (pdsp.IpsetPrev != 0 && pdsp.PpsetPrev[0] != null)
            {
                uint nCurrentTime = DspClock.MsTime;

                if (nCurrentTime > pdsp.PpsetPrev[0].LastUpdatedTimeInMilliseconds + CancelOldPresetAfterMs)
                {
                    DspFreePrevPreset(pdsp);
                }
            }

            if (idsp == IdspRoom || idsp == IdspAutomatic)
            {
                Pset mix = pdsp.Ppset[0] ?? PsetTemplates[0];
                DspMixMin = mix.MixMin;
                DspMixMax = mix.MixMax;
                DspDbMin = mix.DbMin;
                DspDbMixdrop = mix.DbMixdrop;
            }

            pdsp.Xramp.SetEnd();

            pdsp.IpsetSavOneShot = 0;

            if (PsetIsOneShot(pdsp.Ppset[0]) && !PsetIsOneShot(pdsp.PpsetPrev[0]))
                pdsp.IpsetSavOneShot = pdsp.IpsetPrev;

            if (pdsp.PpsetPrev[0] != null && Math.Abs(pdsp.PpsetPrev[0].Fade) > 0.0f)
            {
                pdsp.Xfade = Math.Abs(pdsp.PpsetPrev[0].Fade);
                pdsp.BExpFade = pdsp.PpsetPrev[0].Fade < 0;
            }
            else
            {
                pdsp.Xfade = pdsp.XfadeDefault;
                pdsp.BExpFade = false;
            }

            pdsp.Xramp.Init(pdsp.Xfade, 0, DspMath.PMAX, false);
        }

        internal bool DspHasExpired(int idsp)
        {
            if (idsp < 0 || idsp >= DspLimits.Dsps)
                return false;

            Dsp pdsp = _dsps[idsp];

            if (PsetIsOneShot(pdsp.Ppset[0]))
                return PsetHasExpired(pdsp.Ppset[0]);

            return false;
        }

        internal bool DspIsCrossfading(int idsp, bool bUseMsTimeExpiration)
        {
            if (idsp < 0 || idsp >= DspLimits.Dsps)
                return false;

            Dsp pdsp = _dsps[idsp];

            if (bUseMsTimeExpiration && pdsp.IpsetPrev != 0)
            {
                if (pdsp.Xramp.EndRampTimeInMs < DspClock.MsTime)
                {
                    return false;
                }
            }

            return !pdsp.Xramp.HitEnd;
        }

        internal int DspOneShotPrevious(int idsp)
        {
            if (idsp < 0 || idsp >= DspLimits.Dsps)
                return 0;

            return _dsps[idsp].IpsetSavOneShot;
        }

        internal bool DspPresetIsOff(int idsp)
        {
            if (idsp < 0 || idsp >= DspLimits.Dsps)
                return true;

            Dsp pdsp = _dsps[idsp];

            return pdsp.Ipset == 0 && pdsp.IpsetPrev == 0;
        }

        internal bool DspRoomIsOff() => DspPresetIsOff(IdspRoom);

        internal int DspGetPreset(int idsp)
        {
            if (idsp < 0 || idsp >= DspLimits.Dsps)
                return 0;

            return _dsps[idsp].Ipset;
        }

        internal void DspSetEnabled(int idsp, bool enabled)
        {
            if (idsp < 0 || idsp >= DspLimits.Dsps)
                return;

            _dsps[idsp].Enabled = enabled;
        }

        private static bool FBatchPreset(Pset ppset)
        {
            if (ppset == null)
                return false;

            return ppset.Type == PsetType.Linear || ppset.Type == PsetType.Simple;
        }

        internal void DspProcess(int idsp, SamplePair[] pbfront, int sampleCount)
        {
            if (idsp < 0 || idsp >= DspLimits.Dsps)
                return;

            if (DspOff)
                return;

            if (pbfront == null || sampleCount < 0)
                return;

            Dsp pdsp = _dsps[idsp];

            if (!pdsp.Enabled)
                return;

            if (pdsp.Ipset == 0 && pdsp.IpsetPrev == 0)
                return;

            bool bcrossfading = !pdsp.Xramp.HitEnd;

            if (pdsp.IpsetPrev != 0)
            {
                if (pdsp.Xramp.EndRampTimeInMs < DspClock.MsTime)
                {
                    pdsp.Xramp.SetEnd();
                    bcrossfading = false;
                }
            }

            if (!bcrossfading)
                DspFreePrevPreset(pdsp);

            if (pdsp.Ipset == 0 && pdsp.IpsetPrev == 0)
                return;

            uint nCurrentTime = DspClock.MsTime;

            if (pdsp.Ipset != 0 && pdsp.Ppset[0] != null)
                pdsp.Ppset[0].LastUpdatedTimeInMilliseconds = nCurrentTime;

            if (pdsp.IpsetPrev != 0 && pdsp.PpsetPrev[0] != null)
                pdsp.PpsetPrev[0].LastUpdatedTimeInMilliseconds = nCurrentTime;

            PsetUpdateDuration(pdsp.Ppset[0], sampleCount);

            if (pdsp.CChan == 1)
                DspProcessStereoToMono(pdsp, pbfront, sampleCount, bcrossfading);
            else
                DspProcessStereoToStereo(pdsp, pbfront, sampleCount, bcrossfading);
        }

        private void DspProcessStereoToMono(Dsp pdsp, SamplePair[] pbf, int sampleCount, bool bcrossfading)
        {
            if (!bcrossfading)
            {
                if (pdsp.Ipset == 0)
                    return;

                if (FBatchPreset(pdsp.Ppset[0]))
                {
                    for (int i = 0; i < sampleCount; i++)
                        pbf[i].Left = (pbf[i].Left + pbf[i].Right) >> 1;

                    PsetGetNextN(pdsp.Ppset[0], pbf, sampleCount, DspOp.LeftDuplicate);
                }
                else
                {
                    for (int i = 0; i < sampleCount; i++)
                    {
                        int av = (pbf[i].Left + pbf[i].Right) >> 1;
                        int x = PsetGetNext(pdsp.Ppset[0], av);
                        pbf[i].Left = pbf[i].Right = x;
                    }
                }

                return;
            }

            bool bexp = pdsp.BExpFade;
            bool bfadetostereo = pdsp.Ipset == 0;
            bool bfadefromstereo = pdsp.IpsetPrev == 0;

            if (bfadetostereo || bfadefromstereo)
            {
                for (int i = 0; i < sampleCount; i++)
                {
                    int av = (pbf[i].Left + pbf[i].Right) >> 1;

                    int fl, fr;

                    if (pdsp.Ipset != 0)
                    {
                        fl = fr = PsetGetNext(pdsp.Ppset[0], av);
                    }
                    else
                    {
                        fl = pbf[i].Left;
                        fr = pbf[i].Right;
                    }

                    int flp, frp;

                    if (pdsp.IpsetPrev != 0)
                    {
                        frp = flp = PsetGetNext(pdsp.PpsetPrev[0], av);
                    }
                    else
                    {
                        flp = pbf[i].Left;
                        frp = pbf[i].Right;
                    }

                    int r = pdsp.Xramp.GetNext();

                    pbf[i].Left = bexp ? DspMath.XfadeExp(fl, flp, r) : DspMath.Xfade(fl, flp, r);
                    pbf[i].Right = bexp ? DspMath.XfadeExp(fr, frp, r) : DspMath.Xfade(fr, frp, r);
                }

                return;
            }

            for (int i = 0; i < sampleCount; i++)
            {
                int av = (pbf[i].Left + pbf[i].Right) >> 1;

                int fl = PsetGetNext(pdsp.Ppset[0], av);
                int flp = PsetGetNext(pdsp.PpsetPrev[0], av);

                int r = pdsp.Xramp.GetNext();

                int xfFl = bexp ? DspMath.XfadeExp(fl, flp, r) : DspMath.Xfade(fl, flp, r);

                pbf[i].Left = xfFl;
                pbf[i].Right = xfFl;
            }
        }

        private void DspProcessStereoToStereo(Dsp pdsp, SamplePair[] pbf, int sampleCount, bool bcrossfading)
        {
            if (!bcrossfading)
            {
                if (pdsp.Ipset == 0)
                    return;

                if (FBatchPreset(pdsp.Ppset[0]) && FBatchPreset(pdsp.Ppset[1]))
                {
                    PsetGetNextN(pdsp.Ppset[0], pbf, sampleCount, DspOp.Left);
                    PsetGetNextN(pdsp.Ppset[1], pbf, sampleCount, DspOp.Right);
                }
                else
                {
                    for (int i = 0; i < sampleCount; i++)
                    {
                        int fl = PsetGetNext(pdsp.Ppset[0], pbf[i].Left);
                        int fr = PsetGetNext(pdsp.Ppset[1], pbf[i].Right);

                        pbf[i].Left = fl;
                        pbf[i].Right = fr;
                    }
                }

                return;
            }

            bool bexp = pdsp.BExpFade;

            for (int i = 0; i < sampleCount; i++)
            {
                int fl = pdsp.Ipset == 0 ? pbf[i].Left : PsetGetNext(pdsp.Ppset[0], pbf[i].Left);
                int fr = pdsp.Ipset == 0 ? pbf[i].Right : PsetGetNext(pdsp.Ppset[1], pbf[i].Right);

                int flp = pdsp.IpsetPrev == 0 ? pbf[i].Left : PsetGetNext(pdsp.PpsetPrev[0], pbf[i].Left);
                int frp = pdsp.IpsetPrev == 0 ? pbf[i].Right : PsetGetNext(pdsp.PpsetPrev[1], pbf[i].Right);

                int r = pdsp.Xramp.GetNext();

                pbf[i].Left = bexp ? DspMath.XfadeExp(fl, flp, r) : DspMath.Xfade(fl, flp, r);
                pbf[i].Right = bexp ? DspMath.XfadeExp(fr, frp, r) : DspMath.Xfade(fr, frp, r);
            }
        }
    }
}
