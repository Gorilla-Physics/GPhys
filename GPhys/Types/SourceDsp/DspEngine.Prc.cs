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
    internal sealed class Prc
    {
        public int Type;
        public readonly float[] Prm = new float[DspLimits.PrcParams];
        public object Pdata;

        public void Reset()
        {
            Type = PrcType.Null;
            Array.Clear(Prm, 0, Prm.Length);
            Pdata = null;
        }

        public void CopyFrom(Prc other)
        {
            Type = other.Type;
            Array.Copy(other.Prm, Prm, Prm.Length);
            Pdata = other.Pdata;
        }
    }

    internal partial class DspEngine
    {
        private static readonly object NullProcessor = new object();

        private bool PrcInitAll(Prc[] prcs, int offset, int count)
        {
            bool fok = true;

            if (count == 0)
                count = 1;

            for (int i = 0; i < count; i++)
            {
                Prc pprc = prcs[offset + i];

                pprc.Pdata = PrcVParams(pprc);

                if (pprc.Pdata == null)
                    fok = false;
            }

            return fok;
        }

        private object PrcVParams(Prc pprc)
        {
            switch (pprc.Type)
            {
                default:
                case PrcType.Null: return NullProcessor;
                case PrcType.Dly: return DlyVParams(pprc);
                case PrcType.Rva: return RvaVParams(pprc);
                case PrcType.Flt: return FltVParams(pprc);
                case PrcType.Crs: return CrsVParams(pprc);
                case PrcType.Ptc: return PtcVParams(pprc);
                case PrcType.Env: return EnvVParams(pprc);
                case PrcType.Lfo: return LfoVParams(pprc);
                case PrcType.Efo: return EfoVParams(pprc);
                case PrcType.Mdy: return MdyVParams(pprc);
                case PrcType.Dfr: return DfrVParams(pprc);
                case PrcType.Amp: return AmpVParams(pprc);
            }
        }

        private void PrcFree(Prc pprc)
        {
            if (pprc.Pdata == null)
                return;

            switch (pprc.Type)
            {
                case PrcType.Dly: DlyFree((Dly)pprc.Pdata); break;
                case PrcType.Rva: RvaFree((Rva)pprc.Pdata); break;
                case PrcType.Flt: FltFree((Flt)pprc.Pdata); break;
                case PrcType.Crs: CrsFree((Crs)pprc.Pdata); break;
                case PrcType.Ptc: PtcFree((Ptc)pprc.Pdata); break;
                case PrcType.Env: EnvFree((Env)pprc.Pdata); break;
                case PrcType.Lfo: LfoFree((Lfo)pprc.Pdata); break;
                case PrcType.Efo: EfoFree((Efo)pprc.Pdata); break;
                case PrcType.Mdy: MdyFree((Mdy)pprc.Pdata); break;
                case PrcType.Dfr: DfrFree((Dfr)pprc.Pdata); break;
                case PrcType.Amp: AmpFree((Amp)pprc.Pdata); break;
            }

            pprc.Pdata = null;
        }

        private void PrcFreeAll(Prc[] prcs, int offset, int count)
        {
            for (int i = 0; i < count; i++)
                PrcFree(prcs[offset + i]);
        }

        internal int PrcGetNext(Prc pprc, int x)
        {
            switch (pprc.Type)
            {
                default:
                case PrcType.Null: return x;
                case PrcType.Dly: return DlyGetNext((Dly)pprc.Pdata, x);
                case PrcType.Rva: return RvaGetNext((Rva)pprc.Pdata, x);
                case PrcType.Flt: return FltGetNext((Flt)pprc.Pdata, x);
                case PrcType.Crs: return CrsGetNext((Crs)pprc.Pdata, x);
                case PrcType.Ptc: return PtcGetNext((Ptc)pprc.Pdata, x);
                case PrcType.Env: return EnvGetNext((Env)pprc.Pdata, x);
                case PrcType.Lfo: return LfoGetNext((Lfo)pprc.Pdata, x);
                case PrcType.Efo: return EfoGetNext((Efo)pprc.Pdata, x);
                case PrcType.Mdy: return MdyGetNext((Mdy)pprc.Pdata, x);
                case PrcType.Dfr: return DfrGetNext((Dfr)pprc.Pdata, x);
                case PrcType.Amp: return AmpGetNext((Amp)pprc.Pdata, x);
            }
        }

        private void PrcGetNextN(Prc pprc, SamplePair[] buffer, int sampleCount, int op)
        {
            switch (pprc.Type)
            {
                default:
                case PrcType.Null: return;
                case PrcType.Dly: DlyGetNextN((Dly)pprc.Pdata, buffer, sampleCount, op); return;
                case PrcType.Rva: RvaGetNextN((Rva)pprc.Pdata, buffer, sampleCount, op); return;
                case PrcType.Flt: FltGetNextN((Flt)pprc.Pdata, buffer, sampleCount, op); return;
                case PrcType.Crs: CrsGetNextN((Crs)pprc.Pdata, buffer, sampleCount, op); return;
                case PrcType.Ptc: PtcGetNextN((Ptc)pprc.Pdata, buffer, sampleCount, op); return;
                case PrcType.Env: EnvGetNextN((Env)pprc.Pdata, buffer, sampleCount, op); return;
                case PrcType.Lfo: LfoGetNextN((Lfo)pprc.Pdata, buffer, sampleCount, op); return;
                case PrcType.Efo: EfoGetNextN((Efo)pprc.Pdata, buffer, sampleCount, op); return;
                case PrcType.Mdy: MdyGetNextN((Mdy)pprc.Pdata, buffer, sampleCount, op); return;
                case PrcType.Dfr: DfrGetNextN((Dfr)pprc.Pdata, buffer, sampleCount, op); return;
                case PrcType.Amp: AmpGetNextN((Amp)pprc.Pdata, buffer, sampleCount, op); return;
            }
        }

        private void PrcMod(Prc pprc, float v)
        {
            if (pprc.Pdata == null)
                return;

            switch (pprc.Type)
            {
                case PrcType.Mdy: MdyMod((Mdy)pprc.Pdata, v); return;
                case PrcType.Lfo: LfoMod((Lfo)pprc.Pdata, v); return;
                case PrcType.Ptc: PtcMod((Ptc)pprc.Pdata, v); return;
            }
        }

        private static void PrcCheckParams(Prc pprc, PrmRange[] prng)
        {
            int cprm = Math.Min(prng.Length, pprc.Prm.Length);

            for (int i = 0; i < cprm; i++)
            {
                if (pprc.Prm[i] != 0.0f && (pprc.Prm[i] > prng[i].Hi || pprc.Prm[i] < prng[i].Lo))
                {
                    Log.Chatty("[SourceDsp] clamping out of range parameter " + i);
                    pprc.Prm[i] = DspMath.ClampF(pprc.Prm[i], prng[i].Lo, prng[i].Hi);
                }
            }
        }
    }
}
