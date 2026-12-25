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
    internal static class AdspShape
    {
        public const int Room = 0;
        public const int Duct = 1;
        public const int Hall = 2;
        public const int Tunnel = 3;
        public const int Street = 4;
        public const int Alley = 5;
        public const int Courtyard = 6;
        public const int OpenSpace = 7;
        public const int OpenWall = 8;
        public const int OpenStreet = 9;
        public const int OpenCourtyard = 10;
    }

    internal static class AdspSize
    {
        public const int Small = 0;
        public const int Medium = 1;
        public const int Large = 2;
        public const int Huge = 3;
        public const int Gigantic = 4;
        public const int Max = 5;
    }

    internal static class AdspLength
    {
        public const int Short = 0;
        public const int Medium = 1;
        public const int Long = 2;
        public const int VLong = 3;
        public const int XLong = 4;
        public const int Max = 5;
    }

    internal static class AdspWidth
    {
        public const int Narrow = 0;
        public const int Medium = 1;
        public const int Wide = 2;
        public const int VWide = 3;
        public const int XWide = 4;
        public const int Max = 5;
    }

    internal static class AdspHeight
    {
        public const int Low = 0;
        public const int Medium = 1;
        public const int Tall = 2;
        public const int VTall = 3;
        public const int XTall = 4;
        public const int Max = 5;
    }

    internal static class AdspReflectivity
    {
        public const int Dull = 0;
        public const int Flat = 1;
        public const int Reflective = 2;
        public const int Bright = 3;
        public const int Max = 4;
    }

    internal static class AdspDiffusion
    {
        public const int Empty = 0;
        public const int Sparse = 1;
        public const int Cluttered = 2;
        public const int Full = 3;
        public const int Max = 4;
    }

    internal sealed class AdspAutoParams
    {
        public bool BSkyAbove;
        public int Width;
        public int Length;
        public int Height;
        public float FDiffusion;
        public float FReflectivity;

        public readonly float[] SurfaceRefl = new float[6];

        public int Shape;
        public int Size;
        public int Len;
        public int Wid;
        public int Ht;
        public int Reflectivity;
        public int Diffusion;

        public void CopyFrom(AdspAutoParams o)
        {
            BSkyAbove = o.BSkyAbove;
            Width = o.Width;
            Length = o.Length;
            Height = o.Height;
            FDiffusion = o.FDiffusion;
            FReflectivity = o.FReflectivity;
            Array.Copy(o.SurfaceRefl, SurfaceRefl, 6);
            Shape = o.Shape;
            Size = o.Size;
            Len = o.Len;
            Wid = o.Wid;
            Ht = o.Ht;
            Reflectivity = o.Reflectivity;
            Diffusion = o.Diffusion;
        }
    }

    internal partial class DspEngine
    {
        internal const int DspAutoBase = 60;
        internal const int DspCAutoPresets = 40;

        private const float AroomSmall = 10.0f * 12.0f;
        private const float AroomMedium = 20.0f * 12.0f;
        private const float AroomLarge = 40.0f * 12.0f;
        private const float AroomHuge = 100.0f * 12.0f;

        private const float AroomDuctWidth = 4.0f * 12.0f;
        private const float AroomHallWidth = 8.0f * 12.0f;
        private const float AroomStreetWidth = 12.0f * 12.0f;

        private const float AroomShortLength = 12.0f * 12.0f;
        private const float AroomMediumLength = 24.0f * 12.0f;
        private const float AroomLongLength = 48.0f * 12.0f;
        private const float AroomVLongLength = 96.0f * 12.0f;

        private const float AroomLowHeight = 4.0f * 12.0f;
        private const float AroomMediumHeight = 128f;
        private const float AroomTallHeight = 18.0f * 12.0f;
        private const float AroomVTallHeight = 32.0f * 12.0f;

        private const float AroomNarrowWidth = 6.0f * 12.0f;
        private const float AroomMediumWidth = 12.0f * 12.0f;
        private const float AroomWideWidth = 24.0f * 12.0f;
        private const float AroomVWideWidth = 48.0f * 12.0f;

        private const float AroomDifEmpty = 0.01f;
        private const float AroomDifSparse = 0.1f;
        private const float AroomDifCluttered = 0.3f;

        private const float AroomRefDull = 0.04f;
        private const float AroomRefFlat = 0.50f;
        private const float AroomRefReflective = 0.80f;

        private static bool Between(float a, float b, float c) => a > b && a <= c;

        private static bool AdspIsShaft(AdspAutoParams pa) => pa.Height > 3.0f * pa.Length;
        private static bool AdspIsRoom(AdspAutoParams pa) => pa.Length <= 2.5f * pa.Width;
        private static bool AdspIsHall(AdspAutoParams pa) => pa.Length > 2.5f * pa.Width && Between(pa.Width, AroomDuctWidth, AroomHallWidth);
        private static bool AdspIsTunnel(AdspAutoParams pa) => pa.Length > 4.0f * pa.Width && pa.Width > AroomHallWidth;
        private static bool AdspIsDuct(AdspAutoParams pa) => pa.Length > 4.0f * pa.Width && pa.Width <= AroomDuctWidth;

        private static bool AdspIsCourtyard(AdspAutoParams pa) => pa.Length <= 2.5f * pa.Width;
        private static bool AdspIsAlley(AdspAutoParams pa) => pa.Length > 2.5f * pa.Width && pa.Width <= AroomStreetWidth;

        private static bool AdspIsInside(AdspAutoParams pa) => !pa.BSkyAbove;

        private static bool AdspIsEmpty(AdspAutoParams pa) => pa.FDiffusion <= AroomDifEmpty;
        private static bool AdspIsDiffuse(AdspAutoParams pa) => pa.Diffusion > AdspDiffusion.Sparse;

        private static void AdspGetSize(AdspAutoParams pa)
        {
            pa.Size = (pa.Length <= AroomSmall ? 1 : 0) * AdspSize.Small
                    + (Between(pa.Length, AroomSmall, AroomMedium) ? 1 : 0) * AdspSize.Medium
                    + (Between(pa.Length, AroomMedium, AroomLarge) ? 1 : 0) * AdspSize.Large
                    + (Between(pa.Length, AroomLarge, AroomHuge) ? 1 : 0) * AdspSize.Huge
                    + (pa.Length > AroomHuge ? 1 : 0) * AdspSize.Gigantic;

            pa.Len = (pa.Length <= AroomShortLength ? 1 : 0) * AdspLength.Short
                   + (Between(pa.Length, AroomShortLength, AroomMediumLength) ? 1 : 0) * AdspLength.Medium
                   + (Between(pa.Length, AroomMediumLength, AroomLongLength) ? 1 : 0) * AdspLength.Long
                   + (Between(pa.Length, AroomLongLength, AroomVLongLength) ? 1 : 0) * AdspLength.VLong
                   + (pa.Length > AroomVLongLength ? 1 : 0) * AdspLength.XLong;

            pa.Wid = (pa.Width <= AroomNarrowWidth ? 1 : 0) * AdspWidth.Narrow
                   + (Between(pa.Width, AroomNarrowWidth, AroomMediumWidth) ? 1 : 0) * AdspWidth.Medium
                   + (Between(pa.Width, AroomMediumWidth, AroomWideWidth) ? 1 : 0) * AdspWidth.Wide
                   + (Between(pa.Width, AroomWideWidth, AroomVWideWidth) ? 1 : 0) * AdspWidth.VWide
                   + (pa.Width > AroomVWideWidth ? 1 : 0) * AdspWidth.XWide;

            pa.Ht = (pa.Height <= AroomLowHeight ? 1 : 0) * AdspHeight.Low
                  + (Between(pa.Height, AroomLowHeight, AroomMediumHeight) ? 1 : 0) * AdspHeight.Medium
                  + (Between(pa.Height, AroomMediumHeight, AroomTallHeight) ? 1 : 0) * AdspHeight.Tall
                  + (Between(pa.Height, AroomTallHeight, AroomVTallHeight) ? 1 : 0) * AdspHeight.VTall
                  + (pa.Height > AroomVTallHeight ? 1 : 0) * AdspHeight.XTall;

            pa.Reflectivity = (pa.FReflectivity <= AroomRefDull ? 1 : 0) * AdspReflectivity.Dull
                            + (Between(pa.FReflectivity, AroomRefDull, AroomRefFlat) ? 1 : 0) * AdspReflectivity.Flat
                            + (Between(pa.FReflectivity, AroomRefFlat, AroomRefReflective) ? 1 : 0) * AdspReflectivity.Reflective
                            + (pa.FReflectivity > AroomRefReflective ? 1 : 0) * AdspReflectivity.Bright;

            pa.Diffusion = (pa.FDiffusion <= AroomDifEmpty ? 1 : 0) * AdspDiffusion.Empty
                         + (Between(pa.FDiffusion, AroomDifEmpty, AroomDifSparse) ? 1 : 0) * AdspDiffusion.Sparse
                         + (Between(pa.FDiffusion, AroomDifSparse, AroomDifCluttered) ? 1 : 0) * AdspDiffusion.Cluttered
                         + (pa.FDiffusion > AroomDifCluttered ? 1 : 0) * AdspDiffusion.Full;

            if (pa.Shape != AdspShape.Courtyard && pa.Shape != AdspShape.OpenCourtyard)
            {
                if (pa.Shape == AdspShape.Street || pa.Shape == AdspShape.Alley)
                    pa.Size = pa.Wid;
                else
                    pa.Size = (pa.Len + pa.Wid) / 2;
            }
        }

        private static int AdspCOpenSides(AdspAutoParams pa)
        {
            int count = 0;

            for (int i = 0; i < 4; i++)
            {
                if (pa.SurfaceRefl[i] == 0.0f)
                    count++;
            }

            return count;
        }

        private static void AdspGetAutoShape(AdspAutoParams pa)
        {
            bool bshaft = false;

            if (AdspIsInside(pa))
            {
                if (AdspIsShaft(pa))
                {
                    bshaft = true;
                    int t = pa.Height;
                    pa.Height = pa.Length;
                    pa.Length = t;
                }

                if (AdspIsDuct(pa))
                    pa.Shape = AdspShape.Duct;
                else if (AdspIsHall(pa))
                    pa.Shape = AdspShape.Hall;
                else if (AdspIsTunnel(pa))
                    pa.Shape = AdspShape.Tunnel;
                else
                    pa.Shape = AdspShape.Room;

                AdspGetSize(pa);
            }
            else if (AdspCOpenSides(pa) > 0)
            {
                pa.Shape = AdspShape.OpenCourtyard - (AdspCOpenSides(pa) - 1);
                AdspGetSize(pa);
            }
            else if (AdspIsCourtyard(pa))
            {
                pa.Shape = AdspShape.Courtyard;
                AdspGetSize(pa);
            }
            else if (AdspIsAlley(pa))
            {
                pa.Shape = AdspShape.Alley;
                AdspGetSize(pa);
            }
            else
            {
                pa.Shape = AdspShape.Street;
                AdspGetSize(pa);
            }

            if (bshaft)
            {
                int t = pa.Height;
                pa.Height = pa.Length;
                pa.Length = t;
            }
        }

        private static int AdspFindProc(Pset ppset, int procType, int skip)
        {
            int skipcount = skip;

            for (int i = 0; i < ppset.CPrcs; i++)
            {
                if (ppset.Prcs[i].Type == procType)
                {
                    if (skipcount == 0)
                        return i;

                    skipcount--;
                }
            }

            return -1;
        }

        private static void AdspInterpParam(Pset pnew, Pset pmin, Pset pmax, int procType, int skipprocs,
                                            int iparam, int index, int indexMax, bool bexp)
        {
            int iprocNew = AdspFindProc(pnew, procType, skipprocs);
            int iprocMin = AdspFindProc(pmin, procType, skipprocs);
            int iprocMax = AdspFindProc(pmax, procType, skipprocs);

            if (iprocNew < 0 || iprocMin < 0 || iprocMax < 0)
                return;

            float findex = index / (float)indexMax;
            float vmin = pmin.Prcs[iprocMin].Prm[iparam];
            float vmax = pmax.Prcs[iprocMax].Prm[iparam];

            float vinterp = bexp
                ? vmin + (vmax - vmin) * findex * findex
                : vmin + (vmax - vmin) * findex;

            pnew.Prcs[iprocNew].Prm[iparam] = vinterp;
        }

        private static void AdspSetParam(Pset pnew, int procType, int skipprocs, int iparam, float value)
        {
            int iprocNew = AdspFindProc(pnew, procType, skipprocs);

            if (iprocNew >= 0)
                pnew.Prcs[iprocNew].Prm[iparam] = value;
        }

        private static void AdspSetParamIfNegative(Pset pnew, Pset pmin, Pset pmax, int procType, int skipprocs,
                                                    int iparam, int index, int indexMax, bool bexp, float value)
        {
            int iprocNew = AdspFindProc(pnew, procType, skipprocs);
            int iprocMin = AdspFindProc(pmin, procType, skipprocs);
            int iprocMax = AdspFindProc(pmax, procType, skipprocs);

            if (iprocNew < 0 || iprocMin < 0 || iprocMax < 0)
                return;

            float vmin = pmin.Prcs[iprocMin].Prm[iparam];
            float vmax = pmax.Prcs[iprocMax].Prm[iparam];

            if (vmin < 0.0f || vmax < 0.0f)
                AdspSetParam(pnew, procType, skipprocs, iparam, value);
            else
                AdspInterpParam(pnew, pmin, pmax, procType, skipprocs, iparam, index, indexMax, bexp);
        }

        private static void AdspInterpolatePreset(Pset pnew, Pset pmin, Pset pmax, AdspAutoParams pa, int iskip)
        {
            int i;

            if (iskip == 0)
            {
                pnew.CopyTemplateFrom(pa.Size > AdspSize.Medium ? pmax : pmin);
            }

            for (i = 0; i < DfrParam.Count; i++)
                AdspInterpParam(pnew, pmin, pmax, PrcType.Dfr, iskip, i, pa.Size, AdspSize.Max, false);

            AdspInterpParam(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.Feedback, pa.Size, AdspSize.Max, false);
            AdspInterpParam(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.SizeMin, pa.Size, AdspSize.Max, true);
            AdspInterpParam(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.SizeMax, pa.Size, AdspSize.Max, true);
            AdspInterpParam(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.Gain, pa.Size, AdspSize.Max, false);
            AdspInterpParam(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.NumDelays, pa.Size, AdspSize.Max, false);
            AdspInterpParam(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.ModDly, pa.Size, AdspSize.Max, false);
            AdspInterpParam(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.ModRate, pa.Size, AdspSize.Max, false);

            float w = DspMath.ClampF(pa.Width / 12.0f, 6.0f, 500.0f);
            float l = DspMath.ClampF(pa.Length / 12.0f, 6.0f, 500.0f);
            float h = DspMath.ClampF(pa.Height / 12.0f, 6.0f, 500.0f);

            AdspSetParamIfNegative(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.Width, pa.Wid, AdspWidth.Max, true, w);
            AdspSetParamIfNegative(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.Depth, pa.Len, AdspLength.Max, true, l);
            AdspSetParamIfNegative(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.Height, pa.Ht, AdspHeight.Max, true, h);

            AdspInterpParam(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.FbWidth, pa.Wid, AdspWidth.Max, false);
            AdspInterpParam(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.FbDepth, pa.Len, AdspLength.Max, false);
            AdspInterpParam(pnew, pmin, pmax, PrcType.Rva, iskip, RvaParam.FbHeight, pa.Ht, AdspHeight.Max, false);

            AdspInterpParam(pnew, pmax, pmin, PrcType.Rva, iskip, RvaParam.Cutoff, pa.Reflectivity, AdspReflectivity.Max, false);

            l = DspMath.ClampF(pa.Length * 2.0f / 12.0f, 14.0f, 500.0f);
            w = DspMath.ClampF(pa.Width * 2.0f / 12.0f, 14.0f, 500.0f);

            AdspSetParamIfNegative(pnew, pmin, pmax, PrcType.Dly, iskip, DlyParam.Delay, pa.Len, AdspLength.Max, true, l);

            AdspInterpParam(pnew, pmin, pmax, PrcType.Dly, iskip, DlyParam.Feedback, pa.Len, AdspLength.Max, false);
            AdspInterpParam(pnew, pmin, pmax, PrcType.Dly, iskip, DlyParam.Gain, pa.Len, AdspLength.Max, false);

            AdspSetParamIfNegative(pnew, pmin, pmax, PrcType.Dly, iskip, DlyParam.Tap1, pa.Len, AdspLength.Max, true, w);
            AdspSetParamIfNegative(pnew, pmin, pmax, PrcType.Dly, iskip, DlyParam.Tap2, pa.Len, AdspLength.Max, true, l);
            AdspSetParamIfNegative(pnew, pmin, pmax, PrcType.Dly, iskip, DlyParam.Tap3, pa.Len, AdspLength.Max, true, l);

            AdspInterpParam(pnew, pmax, pmin, PrcType.Dly, iskip, DlyParam.Cutoff, pa.Len, AdspLength.Max, false);
            AdspInterpParam(pnew, pmax, pmin, PrcType.Dly, iskip, DlyParam.QWidth, pa.Len, AdspLength.Max, false);

            for (i = 0; i < MdyParam.Count; i++)
                AdspInterpParam(pnew, pmin, pmax, PrcType.Mdy, iskip, i, pa.Len, AdspLength.Max, false);

            for (i = 0; i < AmpParam.Count; i++)
                AdspInterpParam(pnew, pmin, pmax, PrcType.Amp, iskip, i, pa.Size, AdspSize.Max, false);

            for (i = 0; i < FltParam.Count; i++)
                AdspInterpParam(pnew, pmin, pmax, PrcType.Flt, iskip, i, pa.Size, AdspSize.Max, false);

            for (i = 0; i < PtcParam.Count; i++)
                AdspInterpParam(pnew, pmin, pmax, PrcType.Ptc, iskip, i, pa.Size, AdspSize.Max, false);

            for (i = 0; i < CrsParam.Count; i++)
                AdspInterpParam(pnew, pmin, pmax, PrcType.Crs, iskip, i, pa.Size, AdspSize.Max, false);

            for (i = 0; i < EnvParam.Count; i++)
                AdspInterpParam(pnew, pmin, pmax, PrcType.Env, iskip, i, pa.Size, AdspSize.Max, false);

            for (i = 0; i < EfoParam.Count; i++)
                AdspInterpParam(pnew, pmin, pmax, PrcType.Efo, iskip, i, pa.Size, AdspSize.Max, false);

            for (i = 0; i < LfoParam.Count; i++)
                AdspInterpParam(pnew, pmin, pmax, PrcType.Lfo, iskip, i, pa.Size, AdspSize.Max, false);
        }

        internal int AdspRoomMin = 102;
        internal int AdspDuctMin = 106;
        internal int AdspHallMin = 110;
        internal int AdspTunnelMin = 114;
        internal int AdspStreetMin = 118;
        internal int AdspAlleyMin = 122;
        internal int AdspCourtyardMin = 126;
        internal int AdspOpenSpaceMin = 130;
        internal int AdspOpenWallMin = 130;
        internal int AdspOpenStreetMin = 118;
        internal int AdspOpenCourtyardMin = 126;

        private readonly AdspAutoParams _adspScratch = new AdspAutoParams();
        private readonly Pset _adspNewPset = new Pset();

        internal int DspConstructPreset(bool bskyabove, int width, int length, int height,
                                        float fdiffusion, float freflectivity, float[] psurfRefl, int inode)
        {
            if (inode < 0 || inode >= DspCAutoPresets)
                return 0;

            if (CPsetTemplates == 0)
                return 0;

            AdspAutoParams ap = _adspScratch;

            ap.BSkyAbove = bskyabove;
            ap.Width = width;
            ap.Length = length;
            ap.Height = height;
            ap.FDiffusion = fdiffusion;
            ap.FReflectivity = freflectivity;
            ap.Shape = AdspShape.Room;

            for (int i = 0; i < 6; i++)
                ap.SurfaceRefl[i] = psurfRefl[i];

            if (ap.BSkyAbove)
                ap.SurfaceRefl[4] = 0.0f;

            AdspGetAutoShape(ap);

            int ipsetMin;

            switch (ap.Shape)
            {
                default:
                case AdspShape.Room: ipsetMin = AdspRoomMin; break;
                case AdspShape.Duct: ipsetMin = AdspDuctMin; break;
                case AdspShape.Hall: ipsetMin = AdspHallMin; break;
                case AdspShape.Tunnel: ipsetMin = AdspTunnelMin; break;
                case AdspShape.Street: ipsetMin = AdspStreetMin; break;
                case AdspShape.Alley: ipsetMin = AdspAlleyMin; break;
                case AdspShape.Courtyard: ipsetMin = AdspCourtyardMin; break;
                case AdspShape.OpenSpace: ipsetMin = AdspOpenSpaceMin; break;
                case AdspShape.OpenWall: ipsetMin = AdspOpenWallMin; break;
                case AdspShape.OpenStreet: ipsetMin = AdspOpenStreetMin; break;
                case AdspShape.OpenCourtyard: ipsetMin = AdspOpenCourtyardMin; break;
            }

            if (AdspIsDiffuse(ap))
                ipsetMin += 2;

            int ipsetMax = ipsetMin + 1;

            if (ipsetMin < 0 || ipsetMax >= CPsetTemplates)
            {
                Log.Warn("[SourceDsp] auto room anchors " + ipsetMin + "/" + ipsetMax + " outside the preset table");
                return 0;
            }

            Pset psetMin = PsetTemplates[ipsetMin];
            Pset psetMax = PsetTemplates[ipsetMax];

            AdspInterpolatePreset(_adspNewPset, psetMin, psetMax, ap, 0);
            AdspInterpolatePreset(_adspNewPset, psetMin, psetMax, ap, 1);

            int ipreset = DspAutoBase + inode;

            if (ipreset >= CPsetTemplates)
                return 0;

            PsetTemplates[ipreset].CopyTemplateFrom(_adspNewPset);

            return ipreset;
        }

        internal int LastAutoShape => _adspScratch.Shape;
        internal int LastAutoSize => _adspScratch.Size;
        internal int LastAutoReflectivity => _adspScratch.Reflectivity;
        internal int LastAutoDiffusion => _adspScratch.Diffusion;
    }
}
