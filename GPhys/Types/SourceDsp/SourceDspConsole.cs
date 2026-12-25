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
using System.Globalization;

namespace GPhys.Types.SourceDsp
{
    internal static class SourceDspConsole
    {
        private static bool _registered;

        internal static void Register(GConsole console)
        {
            if (_registered || console == null)
                return;

            _registered = true;

            console.RegisterCommand("dsp_off", args =>
            {
                bool off = args.Length == 0 || Truthy(args[0]);

                SourceDspSystem.Enabled = !off;

                SourceDspSystem sys = SourceDspSystem.Current;

                if (sys != null && sys.Engine != null)
                    sys.Engine.DspOff = off;

                console.Log("[dsp] " + (off ? "off" : "on"));
            });

            console.RegisterCommand("dsp_status", args =>
            {
                SourceDspSystem sys = SourceDspSystem.Current;

                if (sys == null || !sys.Running)
                {
                    console.Log("[dsp] not running");
                    return;
                }

                SourceDspProbes probes = SourceDspProbes.Instance;

                console.Log("[dsp] " + (SourceDspSystem.Enabled ? "on" : "off")
                            + " at " + DspMath.SoundDmaSpeed + " hz");

                console.Log("[dsp] room preset " + sys.Engine.DspGetPreset(sys.IdspRoom)
                            + ", water " + (sys.Underwater ? "yes" : "no")
                            + ", facingaway preset " + SourceDspSystem.FacingAwayPreset);

                console.Log("[dsp] listener " + (SourceDspRoomBus.Receiving ? "receiving" : "bypassed"));
                console.Log("[dsp] " + sys.TapCount + " of " + SourceDspSystem.MaxTaps
                            + " taps, last scene sweep "
                            + sys.LastScanMs.ToString("F1", CultureInfo.InvariantCulture) + " ms");

                if (probes != null)
                {
                    console.Log("[dsp] " + probes.ProbeCount + " cached rooms, spacing "
                                + probes.Spacing.ToString("F1", CultureInfo.InvariantCulture)
                                + (probes.Measuring ? " units, measuring" : " units, idle"));
                }

                console.Log("[dsp] clip table " + SourceDspClips.Count + " entries");
            });

            console.RegisterCommand("dsp_taps", args =>
            {
                if (args.Length > 0 && int.TryParse(args[0]?.ToString(), out int n) && n >= 0)
                    SourceDspSystem.MaxTaps = n;

                console.Log("[dsp] tap cap " + SourceDspSystem.MaxTaps);
            });

            console.RegisterCommand("dsp_rebake", args =>
            {
                SourceDspProbes probes = SourceDspProbes.Instance;

                if (probes == null)
                {
                    console.Log("[dsp] no probe system");
                    return;
                }

                probes.Rebuild();
                console.Log("[dsp] cleared room cache, resampling listener");
            });
        }

        private static bool Truthy(object o)
        {
            string s = o?.ToString();

            if (string.IsNullOrEmpty(s))
                return true;

            return !(s == "0" || string.Equals(s, "false", StringComparison.OrdinalIgnoreCase));
        }
    }
}
