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
using System.Text;
using GPhys.Types.SourceDsp;

namespace GPhys.Tests.SourceDsp
{
    //
    internal static class Program
    {
        private const int SampleRate = 44100;
        private const int BlockSize = 512;
        private const float RenderSeconds = 2.0f;

        private static readonly string BaselinePath =
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "baseline.txt");

        private static int _failures;

        private static int Main(string[] args)
        {
            string wavDir = null;
            bool update = false;
            bool verbose = false;
            int probe = -1;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--wavs":
                        wavDir = i + 1 < args.Length ? args[++i] : "out";
                        break;
                    case "--update":
                        update = true;
                        break;
                    case "--verbose":
                        verbose = true;
                        break;
                    case "--probe":
                        probe = i + 1 < args.Length ? int.Parse(args[++i]) : 0;
                        break;
                }
            }

            Log.Verbose = verbose;

            DspMath.SoundDmaSpeed = SampleRate;
            DspClock.Override = 0;

            Console.WriteLine("Source DSP offline tests, " + SampleRate + " hz, " + BlockSize + " sample blocks");
            Console.WriteLine();

            TestPresetFile(out DspEngine engine, out int presetCount);

            if (engine == null)
                return 1;

            if (probe >= 0)
            {
                Probe(probe);
                return 0;
            }

            TestPrimitives();
            TestFixedPoint();

            List<string> lines = new List<string>();

            TestEveryPreset(engine, presetCount, wavDir, lines);
            TestAutoRooms(lines, wavDir);
            TestFacingBuss(lines, wavDir);
            TestDeterminism();
            TestNoClippingBlowUp(presetCount);

            CompareBaseline(lines, update);
            TestPresetReuse();

            Console.WriteLine();

            if (_failures == 0)
            {
                Console.WriteLine("all checks passed");
                return 0;
            }

            Console.WriteLine(_failures + " check(s) failed");
            return 1;
        }

        private static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "  pass  " : "  FAIL  ") + what);

            if (!ok)
                _failures++;
        }


        private static void TestPresetFile(out DspEngine engine, out int presetCount)
        {
            Console.WriteLine("dsp_presets.txt");

            engine = new DspEngine();

            bool loaded = engine.InitAll(true);

            Check(loaded, "loads");

            presetCount = engine.CPsetTemplates;

            Check(presetCount == 134, "holds 134 presets (got " + presetCount + ")");

            Check(presetCount > 133, "the automatic interpolation anchors are present");

            if (!loaded)
                engine = null;

            Console.WriteLine();
        }

        private static void TestPresetReuse()
        {
            var engine = new DspEngine();
            engine.InitAll(true);
            var samples = new SamplePair[BlockSize];
            for (int channels = 1; channels <= 2; channels++)
            {
                int slot = engine.DspAlloc(0, 100f, channels);
                engine.IdspRoom = slot;
                bool ok = slot >= 0;
                for (int i = 0; ok && i < DspLimits.Presets * 2; i++)
                {
                    engine.DspSetPreset(slot, 14);
                    ok = engine.DspGetPreset(slot) == 14;
                    if (!ok) break;
                    engine.DspProcess(slot, samples, samples.Length);
                    engine.DspSetPreset(slot, 0);
                    engine.DspProcess(slot, samples, samples.Length);
                    engine.ResetRoomPreset();
                    ok = engine.DspRoomIsOff() && !engine.DspIsCrossfading(slot, false);
                }
                Check(ok, "preset slots survive repeated room changes with " + channels + " channel(s)");
                engine.DspFree(slot);
            }
            engine.FreeAll();
        }


        private static void TestPrimitives()
        {
            Console.WriteLine("primitives");

            int d = 7;
            int p = 0;
            bool wrapped = true;

            for (int i = 0; i <= d; i++)
            {
                if (p != i)
                    wrapped = false;

                p = DspPrimitives.PosWrap(d, p + 1);
            }

            Check(wrapped && p == 0, "PosWrap cycles 0..D then back to 0");

            int[] w = new int[d + 1];
            int pw = 0;
            int[] outp = new int[32];

            for (int i = 0; i < outp.Length; i++)
                outp[i] = DspPrimitives.ReverbSimple(d, d, w, ref pw, DspMath.PMAX / 2, DspMath.PMAX,
                                                     i == 0 ? 1000 : 0);

            Check(outp[0] == 1000, "the dry path of a feedback comb is undelayed and unchanged");

            int at = -1;

            for (int i = 1; i < outp.Length; i++)
            {
                if (outp[i] != 0)
                {
                    at = i;
                    break;
                }
            }

            Check(at == d, "the first echo lands " + d + " samples later (got " + at + ")");
            Check(at > 0 && outp[at] == 500, "the echo comes back at the feedback gain");
            Check(at > 0 && at * 2 < outp.Length && outp[at * 2] == 250, "and halves again each pass");

            Check((-1024 >> 2) == -256, "right shift on a negative int keeps its sign");

            Check((int)-1.9f == -1 && (int)1.9f == 1, "float to int truncates toward zero");

            Console.WriteLine();
        }

        private static void TestFixedPoint()
        {
            Console.WriteLine("fixed point");

            Check(DspMath.PMAX == 4096 && DspMath.PBITS == 12, "PBITS 12, PMAX 4096");

            Check(DspMath.MsecToSamps(1000) == SampleRate, "1000 ms is one second of samples");

            Check(DspMath.Clip(40000) == 32767 && DspMath.Clip(-40000) == -32767,
                  "Clip holds the signal inside +/-32767");

            Check(Math.Abs(DspMath.GainToDb(0.5f) - 20f * (float)Math.Log(0.5)) < 0.0001f,
                  "GainToDb keeps source's natural log");

            Check(Math.Abs(DspMath.DbToGain(-6.0206f) - 0.5f) < 0.001f,
                  "DbToGain is base 10, as source has it");

            Console.WriteLine();
        }


        private sealed class Measurement
        {
            public float PeakDb;
            public float RmsDb;
            public float Rt60Ms;
            public int TailMs;
            public bool Silent;
            public bool Clipped;
        }

        private static void TestEveryPreset(DspEngine engine, int presetCount, string wavDir, List<string> lines)
        {
            Console.WriteLine("every preset, impulse response");

            int frames = (int)(RenderSeconds * SampleRate);

            int bad = 0;
            List<int> silentPresets = new List<int>();

            for (int ipset = 0; ipset < presetCount; ipset++)
            {
                DspEngine e = new DspEngine();

                if (!e.InitAll(true))
                {
                    Check(false, "preset " + ipset + " engine init");
                    return;
                }

                int idsp = e.DspAlloc(ipset, 0.0f, 1);

                if (idsp < 0)
                {
                    Check(false, "preset " + ipset + " could not be allocated");
                    bad++;
                    continue;
                }

                SamplePair[] buf = Render(e, idsp, frames, Signal.Impulse);

                Measurement m = Measure(buf, frames);

                if (m.Silent)
                    silentPresets.Add(ipset);

                if (m.Clipped)
                    bad++;

                lines.Add(string.Format(CultureInfo.InvariantCulture,
                    "preset {0,3} peak {1,8:F2} rms {2,8:F2} rt60 {3,8:F1} tail {4,5}",
                    ipset, m.PeakDb, m.RmsDb, m.Rt60Ms, m.TailMs));

                if (wavDir != null)
                    Wav.Write(Path.Combine(wavDir, "preset_" + ipset.ToString("D3") + "_impulse.wav"), buf, frames, SampleRate);

                e.FreeAll();
            }

            Check(bad == 0, "no preset blows past full scale (" + bad + " did)");

            Console.WriteLine("  note  presets silent for a single impulse: "
                              + string.Join(", ", silentPresets));

            Check(!silentPresets.Contains(0), "preset 0 is dsp off and passes the signal");

            Check(silentPresets.Count <= 8,
                  "nearly every preset makes sound from an impulse (" + silentPresets.Count + " silent)");

            for (int i = 0; i < silentPresets.Count; i++)
            {
                int ipset = silentPresets[i];

                if (ipset == 0)
                    continue;

                SamplePair[] tone = RenderPresetBlocked(ipset, Signal.Tone, BlockSize, SampleRate / 2);

                int peak = 0;

                for (int j = 0; j < tone.Length; j++)
                    peak = Math.Max(peak, Math.Abs(tone[j].Left));

                Check(peak > 0, "preset " + ipset + " passes a sustained tone even though an impulse does not open it");
            }

            Console.WriteLine();
        }

        private enum Signal { Impulse, Tone, Noise, Burst }

        private static int Sample(Signal signal, int t, Random rng)
        {
            switch (signal)
            {
                case Signal.Impulse:
                    return t == 0 ? 16384 : 0;

                case Signal.Tone:
                    return (int)(12000.0 * Math.Sin(2.0 * Math.PI * 1000.0 * t / SampleRate));

                case Signal.Noise:
                    return rng.Next(-12000, 12000);

                case Signal.Burst:
                    return t < SampleRate / 10
                        ? (int)(12000.0 * Math.Sin(2.0 * Math.PI * 1000.0 * t / SampleRate))
                        : 0;

                default:
                    return 0;
            }
        }

        private static SamplePair[] Render(DspEngine engine, int idsp, int frames, Signal signal)
        {
            SamplePair[] all = new SamplePair[frames];
            SamplePair[] block = new SamplePair[BlockSize];

            Random rng = new Random(12345);

            int written = 0;

            while (written < frames)
            {
                int n = Math.Min(BlockSize, frames - written);

                for (int i = 0; i < n; i++)
                {
                    int s = Sample(signal, written + i, rng);

                    block[i].Left = s;
                    block[i].Right = s;
                }

                DspClock.Override = (uint)(written * 1000L / SampleRate);

                engine.DspProcess(idsp, block, n);

                Array.Copy(block, 0, all, written, n);

                written += n;
            }

            return all;
        }

        private static Measurement Measure(SamplePair[] buf, int frames)
        {
            Measurement m = new Measurement();

            long peak = 0;
            double sumSq = 0;

            for (int i = 0; i < frames; i++)
            {
                int l = Math.Abs(buf[i].Left);
                int r = Math.Abs(buf[i].Right);

                int a = Math.Max(l, r);

                if (a > peak)
                    peak = a;

                sumSq += (double)buf[i].Left * buf[i].Left;

                if (a > 32767)
                    m.Clipped = true;
            }

            m.Silent = peak == 0;

            m.PeakDb = peak > 0 ? (float)(20.0 * Math.Log10(peak / 32767.0)) : -144f;

            double rms = Math.Sqrt(sumSq / Math.Max(1, frames));
            m.RmsDb = rms > 0 ? (float)(20.0 * Math.Log10(rms / 32767.0)) : -144f;

            int win = SampleRate / 100;
            double threshold = peak / 1000.0;

            int lastLoud = 0;

            for (int i = 0; i + win <= frames; i += win)
            {
                double s = 0;

                for (int j = 0; j < win; j++)
                    s += Math.Abs(buf[i + j].Left);

                if (s / win > threshold)
                    lastLoud = i + win;
            }

            m.Rt60Ms = lastLoud * 1000f / SampleRate;

            int last = 0;

            for (int i = frames - 1; i >= 0; i--)
            {
                if (Math.Abs(buf[i].Left) > 1 || Math.Abs(buf[i].Right) > 1)
                {
                    last = i;
                    break;
                }
            }

            m.TailMs = (int)(last * 1000L / SampleRate);

            return m;
        }


        private sealed class RoomCase
        {
            public string Name;
            public bool SkyAbove;
            public int Width, Length, Height;
            public float Reflectivity;
            public int OpenSides;
            public int ExpectShape;
        }

        private static readonly RoomCase[] Rooms =
        {
            new RoomCase { Name = "duct",        Width = 36,   Length = 300,  Height = 36,   Reflectivity = 0.83f, ExpectShape = AdspShape.Duct },
            new RoomCase { Name = "hall",        Width = 72,   Length = 600,  Height = 120,  Reflectivity = 0.66f, ExpectShape = AdspShape.Hall },
            new RoomCase { Name = "tunnel",      Width = 180,  Length = 3000, Height = 160,  Reflectivity = 0.83f, ExpectShape = AdspShape.Tunnel },
            new RoomCase { Name = "shaft",       Width = 60,   Length = 60,   Height = 400,  Reflectivity = 0.66f, ExpectShape = AdspShape.Hall },
            new RoomCase { Name = "closet",      Width = 100,  Length = 120,  Height = 110,  Reflectivity = 0.66f, ExpectShape = AdspShape.Room },
            new RoomCase { Name = "small room",  Width = 260,  Length = 300,  Height = 130,  Reflectivity = 0.66f, ExpectShape = AdspShape.Room },
            new RoomCase { Name = "big room",    Width = 900,  Length = 1200, Height = 420,  Reflectivity = 0.66f, ExpectShape = AdspShape.Room },
            new RoomCase { Name = "tiled bath",  Width = 120,  Length = 140,  Height = 110,  Reflectivity = 0.99f, ExpectShape = AdspShape.Room },
            new RoomCase { Name = "carpeted",    Width = 300,  Length = 340,  Height = 130,  Reflectivity = 0.03f, ExpectShape = AdspShape.Room },

            new RoomCase { Name = "courtyard",   Width = 900,  Length = 1100, Height = 900,  Reflectivity = 0.66f, SkyAbove = true, ExpectShape = AdspShape.Courtyard },
            new RoomCase { Name = "alley",       Width = 120,  Length = 2000, Height = 900,  Reflectivity = 0.66f, SkyAbove = true, ExpectShape = AdspShape.Alley },
            new RoomCase { Name = "street",      Width = 300,  Length = 2000, Height = 900,  Reflectivity = 0.66f, SkyAbove = true, ExpectShape = AdspShape.Street },

            new RoomCase { Name = "open yard",   Width = 900,  Length = 1100, Height = 4800, Reflectivity = 0.66f, SkyAbove = true, OpenSides = 1, ExpectShape = AdspShape.OpenCourtyard },
            new RoomCase { Name = "open street", Width = 300,  Length = 2000, Height = 4800, Reflectivity = 0.66f, SkyAbove = true, OpenSides = 2, ExpectShape = AdspShape.OpenStreet },
            new RoomCase { Name = "open wall",   Width = 900,  Length = 1100, Height = 4800, Reflectivity = 0.66f, SkyAbove = true, OpenSides = 3, ExpectShape = AdspShape.OpenWall },
            new RoomCase { Name = "open field",  Width = 4000, Length = 4400, Height = 4800, Reflectivity = 0.03f, SkyAbove = true, OpenSides = 4, ExpectShape = AdspShape.OpenSpace },
        };

        private static readonly string[] ShapeNames =
        {
            "room", "duct", "hall", "tunnel", "street", "alley",
            "courtyard", "open space", "open wall", "open street", "open courtyard",
        };

        private static float[] SurfacesFor(RoomCase r)
        {
            float[] surf = new float[6];

            for (int i = 0; i < 4; i++)
                surf[i] = i < r.OpenSides ? 0.0f : r.Reflectivity;

            surf[4] = r.SkyAbove ? 0.0f : r.Reflectivity;
            surf[5] = r.Reflectivity;

            return surf;
        }

        private static void TestAutoRooms(List<string> lines, string wavDir)
        {
            Console.WriteLine("automatic room presets");

            HashSet<int> seen = new HashSet<int>();

            for (int i = 0; i < Rooms.Length; i++)
            {
                RoomCase r = Rooms[i];

                DspEngine engine = new DspEngine();

                if (!engine.InitAll(true))
                {
                    Check(false, "engine init");
                    return;
                }

                int ipset = engine.DspConstructPreset(r.SkyAbove, r.Width, r.Length, r.Height,
                                                      0.0f, r.Reflectivity, SurfacesFor(r), i);

                if (ipset <= 0)
                {
                    Check(false, r.Name + " builds a preset");
                    engine.FreeAll();
                    continue;
                }

                seen.Add(ipset);

                int shape = engine.LastAutoShape;

                Check(shape == r.ExpectShape,
                      r.Name + " reads as " + ShapeNames[r.ExpectShape]
                      + " (got " + (shape >= 0 && shape < ShapeNames.Length ? ShapeNames[shape] : shape.ToString())
                      + ", size " + engine.LastAutoSize + ", preset " + ipset + ")");

                lines.Add(string.Format(CultureInfo.InvariantCulture,
                    "room {0,-12} preset {1,3} shape {2,2} size {3} refl {4} diff {5}",
                    r.Name, ipset, shape, engine.LastAutoSize,
                    engine.LastAutoReflectivity, engine.LastAutoDiffusion));

                int idsp = engine.DspAlloc(ipset, 0.0f, 1);

                if (idsp >= 0)
                {
                    int frames = (int)(RenderSeconds * SampleRate);

                    SamplePair[] buf = Render(engine, idsp, frames, Signal.Burst);

                    Measurement m = Measure(buf, frames);

                    lines.Add(string.Format(CultureInfo.InvariantCulture,
                        "room {0,-12} peak {1,8:F2} rms {2,8:F2} rt60 {3,8:F1} tail {4,5}",
                        r.Name, m.PeakDb, m.RmsDb, m.Rt60Ms, m.TailMs));

                    if (wavDir != null)
                        Wav.Write(Path.Combine(wavDir, "room_" + r.Name.Replace(' ', '_') + ".wav"),
                                  buf, frames, SampleRate);
                }

                engine.FreeAll();
            }

            Check(seen.Count == Rooms.Length,
                  "every room gets its own preset slot (" + seen.Count + " of " + Rooms.Length + ")");

            Console.WriteLine();
        }


        private const float FaceCone = 0.6f;

        private static float FaceScale(float dspFace, bool directional)
        {
            if (!directional)
                return 1f;

            float scale = (dspFace + 1f) / 2f;

            scale *= 1f / FaceCone;

            return Math.Clamp(scale, 0f, 1f);
        }

        private static void TestFacingBuss(List<string> lines, string wavDir)
        {
            Console.WriteLine("facing / facing away split");

            Check(Math.Abs(FaceScale(1.0f, true) - 1f) < 0.0001f, "a sound facing the player is all facing");
            Check(Math.Abs(FaceScale(0.2f, true) - 1f) < 0.0001f, "the cone keeps more than a hemisphere facing");
            Check(Math.Abs(FaceScale(-1.0f, true)) < 0.0001f, "a sound facing straight away is all facing away");

            float square = FaceScale(0.0f, true);

            Check(square > 0.8f && square < 0.85f,
                  "square on splits about 83/17 (" + square.ToString("F3", CultureInfo.InvariantCulture) + ")");

            Check(Math.Abs(FaceScale(-1.0f, false) - 1f) < 0.0001f,
                  "a sound with no facing cone is never split, whichever way it points");

            bool conserved = true;

            for (float dspFace = -1f; dspFace <= 1.0001f; dspFace += 0.1f)
            {
                for (float mix = 0f; mix <= 1.0001f; mix += 0.1f)
                {
                    float scale = FaceScale(dspFace, true);

                    float room = mix;
                    float facing = scale * (1f - mix);
                    float away = (1f - scale) * (1f - mix);

                    if (Math.Abs(room + facing + away - 1f) > 0.0001f)
                        conserved = false;

                    if (room < -0.0001f || facing < -0.0001f || away < -0.0001f)
                        conserved = false;
                }
            }

            Check(conserved, "room, facing and facing away always add back up to the whole sound");

            int frames = SampleRate / 2;

            float lowKept = ToneThrough(30, 1000.0, frames);
            float highKept = ToneThrough(30, 10000.0, frames);

            lines.Add(string.Format(CultureInfo.InvariantCulture,
                "facingaway preset 30 keeps {0:F3} at 1 khz, {1:F3} at 10 khz", lowKept, highKept));

            Check(lowKept > 0.7f,
                  "the facing-away preset passes 1 khz (" + lowKept.ToString("F2", CultureInfo.InvariantCulture) + ")");

            Check(highKept < lowKept * 0.5f,
                  "the facing-away preset muffles 10 khz (" + highKept.ToString("F2", CultureInfo.InvariantCulture)
                  + " against " + lowKept.ToString("F2", CultureInfo.InvariantCulture) + ")");

            Check(FilterIsLinear(30, frames),
                  "the facing-away preset is linear, so per-source filtering matches source's single buss");

            if (wavDir != null)
            {
                SamplePair[] buf = RenderPresetBlocked(30, Signal.Noise, BlockSize, SampleRate);

                Wav.Write(Path.Combine(wavDir, "facingaway_preset_30.wav"), buf, buf.Length, SampleRate);
            }

            Console.WriteLine();
        }

        private static float ToneThrough(int ipset, double hz, int frames)
        {
            DspEngine e = new DspEngine();
            e.InitAll(true);

            int idsp = e.DspAlloc(ipset, 0.0f, 1);

            if (idsp < 0)
                return 0f;

            SamplePair[] block = new SamplePair[BlockSize];

            int written = 0;
            int peak = 0;

            const int amplitude = 12000;

            while (written < frames)
            {
                int n = Math.Min(BlockSize, frames - written);

                for (int i = 0; i < n; i++)
                {
                    int sample = (int)(amplitude * Math.Sin(2.0 * Math.PI * hz * (written + i) / SampleRate));

                    block[i].Left = sample;
                    block[i].Right = sample;
                }

                DspClock.Override = (uint)(written * 1000L / SampleRate);

                e.DspProcess(idsp, block, n);

                if (written > 0)
                {
                    for (int i = 0; i < n; i++)
                        peak = Math.Max(peak, Math.Abs(block[i].Left));
                }

                written += n;
            }

            e.FreeAll();

            return peak / (float)amplitude;
        }

        private static bool FilterIsLinear(int ipset, int frames)
        {
            SamplePair[] a = RenderPresetBlocked(ipset, Signal.Tone, BlockSize, frames);
            SamplePair[] b = RenderPresetBlocked(ipset, Signal.Noise, BlockSize, frames);

            DspEngine e = new DspEngine();
            e.InitAll(true);

            int idsp = e.DspAlloc(ipset, 0.0f, 1);

            if (idsp < 0)
                return false;

            SamplePair[] both = new SamplePair[frames];
            SamplePair[] block = new SamplePair[BlockSize];

            Random rng = new Random(12345);

            int written = 0;

            while (written < frames)
            {
                int n = Math.Min(BlockSize, frames - written);

                for (int i = 0; i < n; i++)
                {
                    int t = written + i;

                    int sum = Sample(Signal.Tone, t, null) + Sample(Signal.Noise, t, rng);

                    block[i].Left = sum;
                    block[i].Right = sum;
                }

                DspClock.Override = (uint)(written * 1000L / SampleRate);

                e.DspProcess(idsp, block, n);

                Array.Copy(block, 0, both, written, n);

                written += n;
            }

            e.FreeAll();

            int worst = 0;

            for (int i = 0; i < frames; i++)
                worst = Math.Max(worst, Math.Abs(both[i].Left - (a[i].Left + b[i].Left)));

            Console.WriteLine("  note  worst difference between filter(a)+filter(b) and filter(a+b): "
                              + worst + " of 32767");

            return worst <= 4;
        }


        private static void TestDeterminism()
        {
            Console.WriteLine("determinism");

            SamplePair[] a = RenderPreset(21, Signal.Noise, out int frames);
            SamplePair[] b = RenderPreset(21, Signal.Noise, out _);

            bool same = true;

            for (int i = 0; i < frames; i++)
            {
                if (a[i].Left != b[i].Left || a[i].Right != b[i].Right)
                {
                    same = false;
                    break;
                }
            }

            Check(same, "two renders of the same preset are bit identical");

            SamplePair[] c = RenderPresetBlocked(21, Signal.Noise, 64, frames);
            SamplePair[] d = RenderPresetBlocked(21, Signal.Noise, 1024, frames);

            bool blockFree = true;
            int firstDiff = -1;

            for (int i = 0; i < frames; i++)
            {
                if (c[i].Left != d[i].Left || c[i].Right != d[i].Right)
                {
                    blockFree = false;
                    firstDiff = i;
                    break;
                }
            }

            Check(blockFree, "the result does not depend on the block size"
                             + (firstDiff >= 0 ? " (differs at sample " + firstDiff + ")" : ""));

            Console.WriteLine();
        }

        private static SamplePair[] RenderPreset(int ipset, Signal signal, out int frames)
        {
            frames = SampleRate / 2;

            return RenderPresetBlocked(ipset, signal, BlockSize, frames);
        }

        private static SamplePair[] RenderPresetBlocked(int ipset, Signal signal, int block, int frames)
        {
            DspEngine e = new DspEngine();
            e.InitAll(true);

            int idsp = e.DspAlloc(ipset, 0.0f, 1);

            SamplePair[] all = new SamplePair[frames];
            SamplePair[] buf = new SamplePair[block];

            Random rng = new Random(12345);

            int written = 0;

            while (written < frames)
            {
                int n = Math.Min(block, frames - written);

                for (int i = 0; i < n; i++)
                {
                    int t = written + i;

                    int s = Sample(signal, t, rng);

                    buf[i].Left = s;
                    buf[i].Right = s;
                }

                DspClock.Override = (uint)(written * 1000L / SampleRate);

                e.DspProcess(idsp, buf, n);

                Array.Copy(buf, 0, all, written, n);

                written += n;
            }

            e.FreeAll();

            return all;
        }


        private static void TestNoClippingBlowUp(int presetCount)
        {
            Console.WriteLine("stability under full scale noise");

            int worst = 0;
            int worstPreset = -1;
            int frames = SampleRate;

            for (int ipset = 0; ipset < presetCount; ipset++)
            {
                DspEngine e = new DspEngine();
                e.InitAll(true);

                int idsp = e.DspAlloc(ipset, 0.0f, 1);

                if (idsp < 0)
                    continue;

                SamplePair[] buf = new SamplePair[BlockSize];

                Random rng = new Random(99);

                int written = 0;
                int peak = 0;

                while (written < frames)
                {
                    int n = Math.Min(BlockSize, frames - written);

                    for (int i = 0; i < n; i++)
                    {
                        int s = rng.Next(-32767, 32767);
                        buf[i].Left = s;
                        buf[i].Right = s;
                    }

                    DspClock.Override = (uint)(written * 1000L / SampleRate);

                    e.DspProcess(idsp, buf, n);

                    for (int i = 0; i < n; i++)
                    {
                        int a = Math.Max(Math.Abs(buf[i].Left), Math.Abs(buf[i].Right));

                        if (a > peak)
                            peak = a;
                    }

                    written += n;
                }

                if (peak > worst)
                {
                    worst = peak;
                    worstPreset = ipset;
                }

                e.FreeAll();
            }

            Check(worst < 32767 * 16,
                  "no preset runs away (worst peak " + worst + " on preset " + worstPreset + ")");

            Console.WriteLine();
        }


        private static void Probe(int ipset)
        {
            DspEngine e = new DspEngine();
            e.InitAll(true);

            if (ipset < 0 || ipset >= e.CPsetTemplates)
            {
                Console.WriteLine("no such preset");
                return;
            }

            Pset t = e.PsetTemplates[ipset];

            Console.WriteLine("preset " + ipset + ": type " + t.Type + ", " + t.CPrcs + " processors,"
                              + " mix " + t.MixMin.ToString("F2", CultureInfo.InvariantCulture)
                              + "-" + t.MixMax.ToString("F2", CultureInfo.InvariantCulture)
                              + ", duration " + t.Duration.ToString("F2", CultureInfo.InvariantCulture));

            for (int i = 0; i < t.CPrcs; i++)
            {
                StringBuilder sb = new StringBuilder();

                sb.Append("  prc ").Append(i).Append(" type ").Append(t.Prcs[i].Type).Append(" prm");

                for (int j = 0; j < DspLimits.PrcParams; j++)
                    sb.Append(' ').Append(t.Prcs[i].Prm[j].ToString("G6", CultureInfo.InvariantCulture));

                Console.WriteLine(sb.ToString());
            }

            e.FreeAll();

            DspEngine e2 = new DspEngine();
            e2.InitAll(true);

            int id = e2.DspAlloc(ipset, 0.0f, 1);

            if (id >= 0)
            {
                Pset live = e2.GetDsp(id).Ppset[0];

                for (int i = 0; i < live.CPrcs; i++)
                {
                    object pdata = live.Prcs[i].Pdata;

                    if (pdata is Rva rva)
                    {
                        Console.WriteLine("  rva m " + rva.M + " parallel " + rva.FParallel
                                          + " moddly " + rva.FModDly
                                          + " flt " + (rva.Pflt != null));

                        for (int k = 0; k < rva.M; k++)
                        {
                            Dly dd = rva.Pdlys[k];

                            if (dd == null)
                            {
                                Console.WriteLine("    dly " + k + " null");
                                continue;
                            }

                            Console.WriteLine("    dly " + k + " type " + dd.Type + " D " + dd.D
                                              + " T " + dd.T + " A " + dd.A + " B " + dd.B);
                        }

                        if (rva.Pflt != null)
                        {
                            Flt f = rva.Pflt;

                            Console.WriteLine("    flt N " + f.N + " M " + f.M + " L " + f.L
                                              + " a " + string.Join(",", f.A[0], f.A[1])
                                              + " b " + string.Join(",", f.B[0], f.B[1]));
                        }
                    }
                    else if (pdata != null)
                    {
                        Console.WriteLine("  prc " + i + " built " + pdata.GetType().Name);
                    }
                }
            }

            e2.FreeAll();

            foreach (Signal sig in new[] { Signal.Impulse, Signal.Tone, Signal.Noise, Signal.Burst })
            {
                SamplePair[] buf = RenderPresetBlocked(ipset, sig, BlockSize, SampleRate);

                Measurement m = Measure(buf, buf.Length);

                Console.WriteLine("  " + sig.ToString().PadRight(8)
                                  + " peak " + m.PeakDb.ToString("F2", CultureInfo.InvariantCulture)
                                  + " rms " + m.RmsDb.ToString("F2", CultureInfo.InvariantCulture)
                                  + " rt60 " + m.Rt60Ms.ToString("F1", CultureInfo.InvariantCulture)
                                  + (m.Silent ? "  SILENT" : ""));
            }
        }


        private static void CompareBaseline(List<string> lines, bool update)
        {
            Console.WriteLine("baseline");

            string path = Path.GetFullPath(BaselinePath);

            StringBuilder sb = new StringBuilder();

            for (int i = 0; i < lines.Count; i++)
                sb.Append(lines[i]).Append('\n');

            string now = sb.ToString();

            if (update || !File.Exists(path))
            {
                File.WriteAllText(path, now);
                Console.WriteLine("  wrote " + path + " (" + lines.Count + " rows)");
                Console.WriteLine();
                return;
            }

            string then = File.ReadAllText(path).Replace("\r\n", "\n");

            if (then == now)
            {
                Check(true, "matches the committed baseline (" + lines.Count + " rows)");
                Console.WriteLine();
                return;
            }

            string[] a = then.Split('\n');
            string[] b = now.Split('\n');

            int shown = 0;

            for (int i = 0; i < Math.Max(a.Length, b.Length) && shown < 20; i++)
            {
                string la = i < a.Length ? a[i] : "<missing>";
                string lb = i < b.Length ? b[i] : "<missing>";

                if (la == lb)
                    continue;

                Console.WriteLine("    was: " + la);
                Console.WriteLine("    now: " + lb);
                shown++;
            }

            Check(false, "matches the committed baseline");

            Console.WriteLine();
        }
    }
}
