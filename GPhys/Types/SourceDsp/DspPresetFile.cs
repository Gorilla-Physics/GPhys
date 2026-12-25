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
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace GPhys.Types.SourceDsp
{
    internal sealed class ComParser
    {
        private const string BreakSet = "{}()':";

        private readonly string _data;
        private int _pos;

        public string Token { get; private set; } = string.Empty;

        public ComParser(string data)
        {
            _data = data ?? string.Empty;
            _pos = 0;
        }

        public void Rewind()
        {
            _pos = 0;
            Token = string.Empty;
        }

        public bool Next()
        {
            Token = string.Empty;

            while (true)
            {
                while (_pos < _data.Length && _data[_pos] <= ' ')
                    _pos++;

                if (_pos >= _data.Length)
                    return false;

                if (_data[_pos] == '/' && _pos + 1 < _data.Length && _data[_pos + 1] == '/')
                {
                    while (_pos < _data.Length && _data[_pos] != '\n')
                        _pos++;
                    continue;
                }

                break;
            }

            char c = _data[_pos];

            if (c == '"')
            {
                _pos++;
                int start = _pos;
                while (_pos < _data.Length && _data[_pos] != '"')
                    _pos++;
                Token = _data.Substring(start, _pos - start);
                if (_pos < _data.Length) _pos++;
                return true;
            }

            if (BreakSet.IndexOf(c) >= 0)
            {
                Token = c.ToString();
                _pos++;
                return true;
            }

            int wordStart = _pos;

            do
            {
                _pos++;
                if (_pos >= _data.Length) break;
                c = _data[_pos];
                if (BreakSet.IndexOf(c) >= 0) break;
            }
            while (c > 32);

            Token = _data.Substring(wordStart, _pos - wordStart);
            return true;
        }
    }

    internal partial class DspEngine
    {
        private const char CharLeftParen = '{';
        private const char CharRightParen = '}';

        private static readonly Dictionary<string, int> DspStringMap =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "NULL", PrcType.Null },
            { "DLY", PrcType.Dly },
            { "RVA", PrcType.Rva },
            { "FLT", PrcType.Flt },
            { "CRS", PrcType.Crs },
            { "PTC", PrcType.Ptc },
            { "ENV", PrcType.Env },
            { "LFO", PrcType.Lfo },
            { "EFO", PrcType.Efo },
            { "MDY", PrcType.Mdy },
            { "DFR", PrcType.Dfr },
            { "AMP", PrcType.Amp },

            { "LP", FltType.LowPass },
            { "HP", FltType.HighPass },
            { "BP", FltType.BandPass },

            { "LO", Quality.Lo },
            { "MED", Quality.Med },
            { "HI", Quality.Hi },
            { "VHI", Quality.VHi },

            { "PLAIN", DlyType.Plain },
            { "ALLPASS", DlyType.AllPass },
            { "LOWPASS", DlyType.LowPass },
            { "DLINEAR", DlyType.Linear },
            { "FLINEAR", DlyType.FLinear },
            { "LOWPASS_4TAP", DlyType.LowPass4Tap },
            { "PLAIN_4TAP", DlyType.Plain4Tap },

            { "SIN", LfoType.Sin },
            { "TRI", LfoType.Tri },
            { "SQR", LfoType.Sqr },
            { "SAW", LfoType.Saw },
            { "RND", LfoType.Rnd },
            { "LOG_IN", LfoType.LogIn },
            { "LOG_OUT", LfoType.LogOut },
            { "LIN_IN", LfoType.LinIn },
            { "LIN_OUT", LfoType.LinOut },

            { "LIN", EnvType.Lin },
            { "EXP", EnvType.Exp },

            { "SIMPLE", PsetType.Simple },
            { "LINEAR", PsetType.Linear },
            { "PARALLEL2", PsetType.Parallel2 },
            { "PARALLEL4", PsetType.Parallel4 },
            { "PARALLEL5", PsetType.Parallel5 },
            { "FEEDBACK", PsetType.Feedback },
            { "FEEDBACK3", PsetType.Feedback3 },
            { "FEEDBACK4", PsetType.Feedback4 },
            { "MOD1", PsetType.Mod },
            { "MOD2", PsetType.Mod2 },
            { "MOD3", PsetType.Mod3 },
        };

        private static bool IsNumberStart(char c) =>
            c == '+' || c == '-' || (c >= '0' && c <= '9');

        private static float ParseFloat(string s)
        {
            if (string.IsNullOrEmpty(s))
                return 0f;

            int end = 0;
            bool seenDigit = false, seenDot = false, seenExp = false;

            while (end < s.Length)
            {
                char c = s[end];

                if (c >= '0' && c <= '9') { seenDigit = true; end++; continue; }
                if ((c == '+' || c == '-') && (end == 0 || (seenExp && (s[end - 1] == 'e' || s[end - 1] == 'E')))) { end++; continue; }
                if (c == '.' && !seenDot && !seenExp) { seenDot = true; end++; continue; }
                if ((c == 'e' || c == 'E') && seenDigit && !seenExp) { seenExp = true; end++; continue; }
                break;
            }

            if (!seenDigit)
                return 0f;

            return float.TryParse(s.Substring(0, end), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
        }

        private static int ParseInt(string s) => (int)ParseFloat(s);

        private static float LookupStringToken(string psz, int ipset)
        {
            if (string.IsNullOrEmpty(psz))
                return 0f;

            if (IsNumberStart(psz[0]))
                return ParseFloat(psz);

            if (DspStringMap.TryGetValue(psz, out int v))
                return v;

            Log.Warn("[SourceDsp] parse error: token '" + psz + "' not in dsp_presets.txt map, preset " + ipset);
            return 0f;
        }

        private static int CountFilePresets(ComParser parser)
        {
            int cpresets = 0;
            bool binpreset = false;
            bool blookleft = false;

            parser.Rewind();

            while (parser.Next())
            {
                if (parser.Token.Length == 0)
                    break;

                if (parser.Token[0] == CharLeftParen)
                {
                    if (!binpreset)
                    {
                        cpresets++;
                        blookleft = true;
                        binpreset = true;
                    }
                    else
                    {
                        blookleft = false;
                    }

                    continue;
                }

                if (parser.Token[0] == CharRightParen)
                {
                    if (binpreset)
                    {
                        if (!blookleft)
                        {
                            blookleft = true;
                        }
                        else
                        {
                            binpreset = false;
                            blookleft = true;
                        }
                    }
                    else
                    {
                        Log.Warn("[SourceDsp] parse error: unexpected '}' in dsp_presets.txt");
                    }
                }
            }

            return cpresets;
        }

        internal bool LoadPresetFile(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                Log.Error("[SourceDsp] dsp_presets.txt is empty or missing");
                return false;
            }

            ComParser parser = new ComParser(text);

            int cpresets = CountFilePresets(parser);

            if (cpresets <= 0)
            {
                Log.Error("[SourceDsp] dsp_presets.txt contains no presets");
                return false;
            }

            Pset[] templates = new Pset[cpresets];
            for (int i = 0; i < cpresets; i++)
                templates[i] = new Pset();

            parser.Rewind();

            for (int j = 0; j < cpresets; j++)
            {
                bool found = false;

                while (parser.Next())
                {
                    if (parser.Token.Length == 0)
                        break;

                    if (parser.Token[0] != CharLeftParen)
                        continue;

                    found = true;
                    break;
                }

                if (!found)
                    break;

                parser.Next(); int ipreset = ParseInt(parser.Token);
                parser.Next(); int itype = (int)LookupStringToken(parser.Token, ipreset);
                parser.Next(); float mixMin = ParseFloat(parser.Token);
                parser.Next(); float mixMax = ParseFloat(parser.Token);
                parser.Next(); float duration = ParseFloat(parser.Token);
                parser.Next(); float fadeout = ParseFloat(parser.Token);
                parser.Next(); float dbMin = ParseFloat(parser.Token);
                parser.Next(); float dbMixdrop = ParseFloat(parser.Token);

                if (ipreset < 0 || ipreset >= cpresets)
                {
                    Log.Warn("[SourceDsp] preset index " + ipreset + " is outside the table of " + cpresets + ", skipped");
                    ipreset = 0;
                }

                Pset pset = templates[ipreset];

                pset.Used = true;
                pset.MixMin = mixMin;
                pset.MixMax = mixMax;
                pset.Duration = duration;
                pset.Fade = fadeout;
                pset.DbMin = dbMin;
                pset.DbMixdrop = dbMixdrop;

                bool fdone = false;
                int cproc = 0;

                while (true)
                {
                    while (true)
                    {
                        if (!parser.Next() || parser.Token.Length == 0)
                        {
                            fdone = true;
                            break;
                        }

                        if (parser.Token[0] == CharLeftParen)
                            break;

                        if (parser.Token[0] == CharRightParen)
                        {
                            fdone = true;
                            break;
                        }
                    }

                    if (fdone)
                        break;

                    parser.Next();

                    int islot = Math.Min(cproc, DspLimits.PresetProcs - 1);

                    pset.Prcs[islot].Type = (int)LookupStringToken(parser.Token, ipreset);

                    int ip = 0;

                    while (true)
                    {
                        if (!parser.Next() || parser.Token.Length == 0)
                            break;

                        if (parser.Token[0] == CharRightParen)
                            break;

                        if (ip < DspLimits.PrcParams)
                            pset.Prcs[islot].Prm[ip] = LookupStringToken(parser.Token, ipreset);

                        ip++;
                        ip = Math.Min(ip, DspLimits.PrcParams);
                    }

                    cproc++;

                    if (cproc > DspLimits.PresetProcs)
                        Log.Warn("[SourceDsp] parse error: missing } or too many processors in preset " + ipreset);

                    cproc = Math.Min(cproc, DspLimits.PresetProcs);
                }

                if (cproc == 1)
                    itype = PsetType.Simple;

                pset.Type = itype;
                pset.CPrcs = cproc;
            }

            PsetTemplates = templates;
            CPsetTemplates = cpresets;

            Log.Info("[SourceDsp] loaded " + cpresets + " dsp presets");
            return true;
        }

        internal const string PresetResourceName = "GPhys.SourceDspPresets";

        internal static Func<string> PresetTextProvider;

        internal bool LoadPresetFile()
        {
            if (PresetTextProvider != null)
            {
                string supplied = PresetTextProvider();

                if (!string.IsNullOrEmpty(supplied))
                    return LoadPresetFile(supplied);
            }

            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();

                using (Stream s = asm.GetManifestResourceStream(PresetResourceName))
                {
                    if (s == null)
                    {
                        Log.Error("[SourceDsp] embedded resource " + PresetResourceName + " not found");
                        return false;
                    }

                    using (StreamReader r = new StreamReader(s))
                        return LoadPresetFile(r.ReadToEnd());
                }
            }
            catch (Exception e)
            {
                Log.Exception(e);
                return false;
            }
        }
    }
}
