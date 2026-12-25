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

using System.Runtime.CompilerServices;

namespace GPhys.Types.SourceDsp
{
    internal static class DspPrimitives
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int IirFilterUpdateOrderN(int cdenom, int[] denom, int cnumer, int[] numer, int[] psamp, int input)
        {
            int cmax = cdenom > cnumer ? cdenom : cnumer;
            int in0 = input;

            for (int i = cdenom; i >= 1; i--)
                in0 -= (denom[i] * psamp[i]) >> DspMath.PBITS;

            psamp[0] = in0;

            int outv = 0;
            for (int i = cnumer; i >= 1; i--)
                outv += (numer[i] * psamp[i]) >> DspMath.PBITS;
            outv += (numer[0] * psamp[0]) >> DspMath.PBITS;

            for (int i = cmax; i >= 1; i--)
                psamp[i] = psamp[i - 1];

            return outv;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int IirFilterUpdateOrder1(int[] denom, int cnumer, int[] numer, int[] psamp, int input)
        {
            if (psamp[0] == 0 && psamp[1] == 0 && input == 0)
                return 0;

            psamp[0] = input - ((denom[1] * psamp[1]) >> DspMath.PBITS);

            int outv = ((numer[1] * psamp[1]) + (numer[0] * psamp[0])) >> DspMath.PBITS;

            psamp[1] = psamp[0];

            return outv;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetDly(int dlysize, int[] w, int p, int tdelay)
        {
            int pout = p + tdelay;
            if (pout <= dlysize)
                return w[pout];
            return w[pout - dlysize - 1];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int DlyUpdate(int dlysize, int p)
        {
            p--;
            if (p < 0)
                p += dlysize + 1;
            return p;
        }

        public static int ReverbSimple(int delaysize, int tdelay, int[] w, ref int p, int fbgain, int outgain, int input)
        {
            int sD = GetDly(delaysize, w, p, tdelay);
            int outv = input + ((fbgain * sD) >> DspMath.PBITS);
            w[p] = outv;
            p = DlyUpdate(delaysize, p);
            return (outv * outgain) >> DspMath.PBITS;
        }

        public static int ReverbSimpleXfade(int delaysize, int tdelay, int tdelaynew, int xf, int[] w, ref int p, int fbgain, int outgain, int input)
        {
            int sD = GetDly(delaysize, w, p, tdelay);
            int sDnew = GetDly(delaysize, w, p, tdelaynew);
            sD = sD + (((sDnew - sD) * xf) >> DspMath.PBITS);

            int outv = input + ((fbgain * sD) >> DspMath.PBITS);
            w[p] = outv;
            p = DlyUpdate(delaysize, p);
            return (outv * outgain) >> DspMath.PBITS;
        }

        public static int ReverbSimpleMultitap(int delaysize, int tdelay0, int tdelay1, int tdelay2, int tdelay3, int[] w, ref int p, int fbgain, int outgain, int input)
        {
            int s1 = GetDly(delaysize, w, p, tdelay0);
            int s2 = GetDly(delaysize, w, p, tdelay1);
            int s3 = GetDly(delaysize, w, p, tdelay2);
            int s4 = GetDly(delaysize, w, p, tdelay3);

            int sum = s1 + s2 + s3 + s4;

            w[p] = input + ((s4 * fbgain) >> DspMath.PBITS);
            p = DlyUpdate(delaysize, p);

            return ((sum + input) * outgain) >> DspMath.PBITS;
        }

        public static int ReverbSimpleMultitapXfade(int delaysize, int tdelay0, int tdelaynew, int xf, int tdelay1, int tdelay2, int tdelay3, int[] w, ref int p, int fbgain, int outgain, int input)
        {
            int sD = GetDly(delaysize, w, p, tdelay3);
            int sDnew = GetDly(delaysize, w, p, tdelaynew);

            int s4 = sD + (((sDnew - sD) * xf) >> DspMath.PBITS);

            int s1 = GetDly(delaysize, w, p, tdelay0);
            int s2 = GetDly(delaysize, w, p, tdelay1);
            int s3 = GetDly(delaysize, w, p, tdelay2);

            int sum = s1 + s2 + s3 + s4;

            w[p] = input + ((s4 * fbgain) >> DspMath.PBITS);
            p = DlyUpdate(delaysize, p);

            return ((sum + input) * outgain) >> DspMath.PBITS;
        }

        public static int DelayLinear(int delaysize, int tdelay, int[] w, ref int p, int input)
        {
            int outv = GetDly(delaysize, w, p, tdelay);
            w[p] = input;
            p = DlyUpdate(delaysize, p);
            return outv;
        }

        public static int DelayLinearXfade(int delaysize, int tdelay, int tdelaynew, int xf, int[] w, ref int p, int input)
        {
            int outv = GetDly(delaysize, w, p, tdelay);
            int outnew = GetDly(delaysize, w, p, tdelaynew);
            outv = outv + (((outnew - outv) * xf) >> DspMath.PBITS);

            w[p] = input;
            p = DlyUpdate(delaysize, p);
            return outv;
        }

        public static int DelayLowPass(int delaysize, int tdelay, int[] w, ref int p, int fbgain, int outgain,
                                        int[] denom, int ll, int[] numer, int[] pfsamps, int input)
        {
            int sD = GetDly(delaysize, w, p, tdelay);

            int outv = input + IirFilterUpdateOrder1(denom, ll, numer, pfsamps, sD);

            w[p] = outv;
            p = DlyUpdate(delaysize, p);

            return (outv * outgain) >> DspMath.PBITS;
        }

        public static int DelayLowpassXfade(int delaysize, int tdelay, int tdelaynew, int xf, int[] w, ref int p, int fbgain, int outgain,
                                             int[] denom, int ll, int[] numer, int[] pfsamps, int input)
        {
            int sD = GetDly(delaysize, w, p, tdelay);
            int sDnew = GetDly(delaysize, w, p, tdelaynew);
            sD = sD + (((sDnew - sD) * xf) >> DspMath.PBITS);

            int outv = input + IirFilterUpdateOrder1(denom, ll, numer, pfsamps, sD);

            w[p] = outv;
            p = DlyUpdate(delaysize, p);

            return (outv * outgain) >> DspMath.PBITS;
        }

        public static int DelayLowpassMultitap(int delaysize, int tdelay0, int tdelay1, int tdelay2, int tdelay3, int[] w, ref int p,
                                                int fbgain, int outgain, int[] denom, int ll, int[] numer, int[] pfsamps, int input)
        {
            int s1 = GetDly(delaysize, w, p, tdelay0);
            int s2 = GetDly(delaysize, w, p, tdelay1);
            int s3 = GetDly(delaysize, w, p, tdelay2);
            int s4 = GetDly(delaysize, w, p, tdelay3);

            int sum = s1 + s2 + s3 + s4;

            int s0 = input + IirFilterUpdateOrder1(denom, ll, numer, pfsamps, s4);

            w[p] = s0;
            p = DlyUpdate(delaysize, p);

            return ((sum + input) * outgain) >> DspMath.PBITS;
        }

        public static int DelayLowpassMultitapXfade(int delaysize, int tdelay0, int tdelaynew, int xf, int tdelay1, int tdelay2, int tdelay3,
                                                     int[] w, ref int p, int fbgain, int outgain, int[] denom, int ll, int[] numer, int[] pfsamps, int input)
        {
            int sD = GetDly(delaysize, w, p, tdelay3);
            int sDnew = GetDly(delaysize, w, p, tdelaynew);

            int s4 = sD + (((sDnew - sD) * xf) >> DspMath.PBITS);

            int s1 = GetDly(delaysize, w, p, tdelay0);
            int s2 = GetDly(delaysize, w, p, tdelay1);
            int s3 = GetDly(delaysize, w, p, tdelay2);

            int sum = s1 + s2 + s3 + s4;

            int s0 = input + IirFilterUpdateOrder1(denom, ll, numer, pfsamps, s4);

            w[p] = s0;
            p = DlyUpdate(delaysize, p);

            return ((sum + input) * outgain) >> DspMath.PBITS;
        }

        public static int DelayLinearLowPass(int delaysize, int tdelay, int[] w, ref int p, int fbgain, int outgain,
                                              int[] denom, int cnumer, int[] numer, int[] pfsamps, int input)
        {
            int sD = GetDly(delaysize, w, p, tdelay);

            int outv = IirFilterUpdateOrder1(denom, cnumer, numer, pfsamps, sD);

            w[p] = input;
            p = DlyUpdate(delaysize, p);

            return (outv * outgain) >> DspMath.PBITS;
        }

        public static int DelayLinearLowpassXfade(int delaysize, int tdelay, int tdelaynew, int xf, int[] w, ref int p, int fbgain, int outgain,
                                                   int[] denom, int cnumer, int[] numer, int[] pfsamps, int input)
        {
            int sD = GetDly(delaysize, w, p, tdelay);
            int sDnew = GetDly(delaysize, w, p, tdelaynew);
            sD = sD + (((sDnew - sD) * xf) >> DspMath.PBITS);

            int outv = IirFilterUpdateOrder1(denom, cnumer, numer, pfsamps, sD);

            w[p] = input;
            p = DlyUpdate(delaysize, p);

            return (outv * outgain) >> DspMath.PBITS;
        }

        public static int DelayAllpass(int delaysize, int tdelay, int[] w, ref int p, int fbgain, int outgain, int input)
        {
            int sD = GetDly(delaysize, w, p, tdelay);
            int s0 = input + ((fbgain * sD) >> DspMath.PBITS);

            int outv = ((-fbgain * s0) >> DspMath.PBITS) + sD;
            w[p] = s0;
            p = DlyUpdate(delaysize, p);

            return (outv * outgain) >> DspMath.PBITS;
        }

        public static int DelayAllpassXfade(int delaysize, int tdelay, int tdelaynew, int xf, int[] w, ref int p, int fbgain, int outgain, int input)
        {
            int sD = GetDly(delaysize, w, p, tdelay);
            int sDnew = GetDly(delaysize, w, p, tdelaynew);
            sD = sD + (((sDnew - sD) * xf) >> DspMath.PBITS);

            int s0 = input + ((fbgain * sD) >> DspMath.PBITS);

            int outv = ((-fbgain * s0) >> DspMath.PBITS) + sD;
            w[p] = s0;
            p = DlyUpdate(delaysize, p);

            return (outv * outgain) >> DspMath.PBITS;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Xfade(int yfadein, int yfadeout, int nsamples, int isample)
        {
            int m = (isample << DspMath.PBITS) / nsamples;
            return (yfadeout + (yfadein - yfadeout) * m) >> DspMath.PBITS;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int PosWrap(int d, int i)
        {
            if (i > d) i -= d + 1;
            if (i < 0) i += d + 1;
            return i;
        }
    }
}
