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
    internal sealed class Pset
    {
        public int Type;
        public int CPrcs;

        public readonly Prc[] Prcs = new Prc[DspLimits.PresetProcs];

        public float MixMin;
        public float MixMax;
        public float DbMin;
        public float DbMixdrop;
        public float Duration;
        public float Fade;

        public int CsampDuration;

        public readonly int[] W = new int[DspLimits.PresetStates];
        public bool Used;

        public uint LastUpdatedTimeInMilliseconds;

        public Pset()
        {
            for (int i = 0; i < Prcs.Length; i++)
                Prcs[i] = new Prc();
        }

        public void Clear()
        {
            Type = 0;
            CPrcs = 0;
            for (int i = 0; i < Prcs.Length; i++)
                Prcs[i].Reset();
            MixMin = MixMax = DbMin = DbMixdrop = Duration = Fade = 0f;
            CsampDuration = 0;
            Array.Clear(W, 0, W.Length);
            Used = false;
            LastUpdatedTimeInMilliseconds = 0;
        }

        public void ClearState() => Array.Clear(W, 0, W.Length);

        public void CopyTemplateFrom(Pset template)
        {
            Type = template.Type;
            CPrcs = template.CPrcs;

            for (int i = 0; i < Prcs.Length; i++)
            {
                Prcs[i].Type = template.Prcs[i].Type;
                Array.Copy(template.Prcs[i].Prm, Prcs[i].Prm, Prcs[i].Prm.Length);
                Prcs[i].Pdata = null;
            }

            MixMin = template.MixMin;
            MixMax = template.MixMax;
            DbMin = template.DbMin;
            DbMixdrop = template.DbMixdrop;
            Duration = template.Duration;
            Fade = template.Fade;

            CsampDuration = 0;
            Array.Clear(W, 0, W.Length);
            LastUpdatedTimeInMilliseconds = 0;
        }
    }

    internal partial class DspEngine
    {
        private readonly Pset[] _psets = new Pset[DspLimits.Presets];

        internal Pset[] PsetTemplates = new Pset[0];
        internal int CPsetTemplates;

        private void PsetInitAll()
        {
            for (int i = 0; i < _psets.Length; i++)
            {
                if (_psets[i] == null) _psets[i] = new Pset();
                _psets[i].Clear();
            }
        }

        internal static bool PsetIsOneShot(Pset ppset) => ppset != null && ppset.Duration > 0.0f;

        internal static bool PsetHasExpired(Pset ppset)
        {
            if (!PsetIsOneShot(ppset))
                return false;

            return ppset.CsampDuration <= 0;
        }

        internal static void PsetUpdateDuration(Pset ppset, int sampleCount)
        {
            if (PsetIsOneShot(ppset))
            {
                if (ppset.CsampDuration > 0)
                    ppset.CsampDuration -= sampleCount;
            }
        }

        private void PsetFree(Pset ppset)
        {
            if (ppset == null) return;

            PrcFreeAll(ppset.Prcs, 0, ppset.CPrcs);
            ppset.Clear();
        }

        private void PsetFreeAll()
        {
            for (int i = 0; i < _psets.Length; i++)
                PsetFree(_psets[i]);
        }

        private Pset PsetAlloc(int ipsettemplate)
        {
            if (CPsetTemplates == 0)
                return null;

            if (ipsettemplate >= CPsetTemplates || ipsettemplate < 0)
                ipsettemplate = 0;

            Pset ppset = null;

            for (int i = 0; i < _psets.Length; i++)
            {
                if (!_psets[i].Used)
                {
                    ppset = _psets[i];
                    break;
                }
            }

            if (ppset == null)
                return null;

            ppset.Clear();

            ppset.CopyTemplateFrom(PsetTemplates[ipsettemplate]);

            ppset.Used = true;

            ppset.ClearState();

            if (!PrcInitAll(ppset.Prcs, 0, ppset.CPrcs))
            {
                Log.Warn("[SourceDsp] preset " + ipsettemplate + " failed to init");
                PrcFreeAll(ppset.Prcs, 0, ppset.CPrcs);
                ppset.Clear();
                return null;
            }

            if (PsetIsOneShot(ppset))
                ppset.CsampDuration = DspMath.SecToSamps(ppset.Duration);

            return ppset;
        }

        private void PsetGetNextN(Pset ppset, SamplePair[] buffer, int sampleCount, int op)
        {
            int count = ppset.CPrcs;

            switch (ppset.Type)
            {
                default:
                case PsetType.Simple:
                    PrcGetNextN(ppset.Prcs[0], buffer, sampleCount, op);
                    return;

                case PsetType.Linear:
                    for (int i = 0; i < count; i++)
                        PrcGetNextN(ppset.Prcs[i], buffer, sampleCount, op);
                    return;
            }
        }

        internal int PsetGetNext(Pset ppset, int x)
        {
            if (ppset.Type == PsetType.Simple)
                return PrcGetNext(ppset.Prcs[0], x);

            Prc[] p = ppset.Prcs;
            int count = ppset.CPrcs;

            if (ppset.Type == PsetType.Linear)
            {
                int y = x;

                int n = count == 0 ? 1 : Math.Min(count, DspLimits.PresetProcs);

                for (int i = 0; i < n; i++)
                    y = PrcGetNext(p[i], y);

                return y;
            }

            int[] w = ppset.W;
            w[0] = x;

            switch (ppset.Type)
            {
                default:
                case PsetType.Parallel2:
                    {
                        w[3] = w[1] + w[2];

                        w[1] = PrcGetNext(p[0], w[0]);
                        w[2] = PrcGetNext(p[1], w[0]);

                        return w[3];
                    }

                case PsetType.Parallel4:
                    {
                        w[5] = w[2] + w[4];

                        w[2] = PrcGetNext(p[1], w[1]);
                        w[4] = PrcGetNext(p[3], w[3]);

                        w[1] = PrcGetNext(p[0], w[0]);
                        w[3] = PrcGetNext(p[2], w[0]);

                        return w[5];
                    }

                case PsetType.Parallel5:
                    {
                        w[5] = w[2] + w[4];

                        w[2] = PrcGetNext(p[1], w[1]);
                        w[4] = PrcGetNext(p[3], w[3]);

                        w[1] = PrcGetNext(p[0], w[0]);
                        w[3] = PrcGetNext(p[2], w[0]);

                        return PrcGetNext(p[4], w[5]);
                    }

                case PsetType.Feedback:
                    {
                        w[2] = w[1] + w[6];

                        w[6] = PrcGetNext(p[4], w[5]);
                        w[5] = PrcGetNext(p[3], w[4]);

                        w[4] = PrcGetNext(p[2], w[3]);
                        w[3] = PrcGetNext(p[1], w[2]);
                        w[1] = PrcGetNext(p[0], w[0]);

                        return w[4];
                    }

                case PsetType.Feedback3:
                    {
                        w[1] = w[0] + w[4];

                        w[4] = PrcGetNext(p[2], w[3]);
                        w[3] = PrcGetNext(p[1], w[2]);
                        w[2] = PrcGetNext(p[0], w[1]);

                        return w[2];
                    }

                case PsetType.Feedback4:
                    {
                        w[1] = w[0] + w[4];

                        w[5] = PrcGetNext(p[3], w[2]);
                        w[4] = PrcGetNext(p[2], w[3]);
                        w[3] = PrcGetNext(p[1], w[2]);
                        w[2] = PrcGetNext(p[0], w[1]);

                        return w[2];
                    }

                case PsetType.Mod:
                    {
                        w[4] = PrcGetNext(p[3], w[3]);

                        w[3] = PrcGetNext(p[2], w[1]);

                        PrcMod(p[2], w[2] / (float)DspMath.PMAX);

                        w[2] = PrcGetNext(p[0], w[0]);

                        w[1] = PrcGetNext(p[1], w[0]);

                        return w[4];
                    }

                case PsetType.Mod2:
                    {
                        PrcMod(p[1], w[1] / (float)DspMath.PMAX);

                        w[1] = PrcGetNext(p[0], w[0]);

                        w[2] = PrcGetNext(p[1], w[0]);

                        return w[2];
                    }

                case PsetType.Mod3:
                    {
                        w[3] = PrcGetNext(p[2], w[2]);

                        PrcMod(p[1], w[1] / (float)DspMath.PMAX);

                        w[1] = PrcGetNext(p[0], w[0]);

                        w[2] = PrcGetNext(p[1], w[0]);

                        return w[2];
                    }
            }
        }
    }
}
