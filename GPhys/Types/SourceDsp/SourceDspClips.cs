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
using UnityEngine;

namespace GPhys.Types.SourceDsp
{
    internal struct DspClipSettings
    {
        public float SndLvl;
        public bool Dry;
        public int ChanPreset;
        public bool Omni;
        public bool Directional;

        public static DspClipSettings Default => new DspClipSettings
        {
            SndLvl = SourceSndLvl.Norm,
            Dry = false,
            ChanPreset = 0,
            Omni = false,
            Directional = false,
        };
    }

    internal static class SourceSndLvl
    {
        public const float None = 0f;
        public const float Idle = 60f;
        public const float Static = 66f;
        public const float Norm = 75f;
        public const float Talking = 80f;
        public const float Gunfire = 140f;

        public static float Parse(string name)
        {
            if (string.IsNullOrEmpty(name))
                return Norm;

            string s = name.Trim();

            switch (s.ToUpperInvariant())
            {
                case "SNDLVL_NONE": return None;
                case "SNDLVL_IDLE": return Idle;
                case "SNDLVL_STATIC": return Static;
                case "SNDLVL_NORM": return Norm;
                case "SNDLVL_TALKING": return Talking;
                case "SNDLVL_GUNFIRE": return Gunfire;
            }

            if (s.StartsWith("SNDLVL_", StringComparison.OrdinalIgnoreCase))
            {
                string digits = s.Substring(7);

                int end = 0;
                while (end < digits.Length && digits[end] >= '0' && digits[end] <= '9')
                    end++;

                if (end > 0 && int.TryParse(digits.Substring(0, end), out int db))
                    return db;
            }

            if (float.TryParse(s, out float v))
                return v;

            return Norm;
        }
    }

    internal static class SourceDspClips
    {
        private static readonly Dictionary<string, DspClipSettings> Settings =
            new Dictionary<string, DspClipSettings>(1024, StringComparer.OrdinalIgnoreCase);

        private static readonly List<string> ClipNames = new List<string>(1024);

        internal static int Count => Settings.Count;
        internal static IReadOnlyList<string> Names => ClipNames;
        internal static bool Built { get; private set; }

        private static readonly HashSet<string> Scripted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static readonly string[] DryFolders = { "music", "ui", "hud" };
        private static readonly string[] DryPrefixes = { "music_", "ui_", "hud_", "deck_ui_", "menu", "open menu", "launch_upmenu", "launch_dnmenu" };

        // clips with no soundscript of their own that are louder than a normal sound.
        private static readonly (string prefix, float level)[] LoudClips =
        {
            ("pistol_dav", SourceSndLvl.Gunfire), ("smg1_dav", SourceSndLvl.Gunfire), ("ar2_fire", SourceSndLvl.Gunfire),
            ("ar_2fire", SourceSndLvl.Gunfire), ("ar2secondar", SourceSndLvl.Gunfire), ("shotgun_fire_dav", SourceSndLvl.Gunfire),
            ("shotgun_alt_fire_dav", SourceSndLvl.Gunfire), ("357_fire", SourceSndLvl.Gunfire), ("357_shot", SourceSndLvl.Gunfire),
            ("npc_sniper_fire", SourceSndLvl.Gunfire), ("xbow_fire", SourceSndLvl.Gunfire), ("grenade_launcher", SourceSndLvl.Gunfire),
            ("rocketfire", SourceSndLvl.Gunfire),
            ("advisorheadvx", 100f), ("advisor_scream", 100f), ("advisor_screenvx", 100f), ("advisor_speak", 100f), ("advisor_pain", 100f),
            ("gonarch_", 90f),
        };

        // whole folders and the start of the file name only. "hud_" anywhere also caught every thud,
        // and voices are in the room like everything else.
        private static bool LooksDry(string path)
        {
            string[] parts = path.ToLowerInvariant().Split('/', '\\');
            for (int i = 0; i < parts.Length - 1; i++)
                if (Array.IndexOf(DryFolders, parts[i]) >= 0) return true;
            string file = parts[parts.Length - 1];
            foreach (string prefix in DryPrefixes)
                if (file.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }

        private static float DefaultSndLvl(string path)
        {
            string file = path.Substring(path.LastIndexOfAny(new[] { '/', '\\' }) + 1);
            foreach (var (prefix, level) in LoudClips)
                if (file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return level;
            return SourceSndLvl.Norm;
        }

        private static float DefaultSndLvlForChannel(string channel)
        {
            if (string.IsNullOrEmpty(channel))
                return SourceSndLvl.Norm;

            switch (channel.Trim().ToUpperInvariant())
            {
                case "CHAN_VOICE":
                case "CHAN_VOICE2":
                case "CHAN_VOICE_BASE": return SourceSndLvl.Talking;
                case "CHAN_WEAPON": return SourceSndLvl.Gunfire;
                case "CHAN_STATIC": return SourceSndLvl.Static;
                default: return SourceSndLvl.Norm;
            }
        }

        internal static void Clear()
        {
            Settings.Clear();
            ClipNames.Clear();
            Scripted.Clear();
            Built = false;
        }

        internal static void Build()
        {
            Clear();

            AssetBundle bundle = Plugin.Instance != null ? Plugin.Instance.AssetBundle : null;

            if (bundle != null)
            {
                string[] names;

                try
                {
                    names = bundle.GetAllAssetNames();
                }
                catch (Exception e)
                {
                    Log.Exception(e, "listing bundle assets for the dsp clip table");
                    names = null;
                }

                if (names != null)
                {
                    for (int i = 0; i < names.Length; i++)
                    {
                        string n = names[i];

                        if (string.IsNullOrEmpty(n))
                            continue;

                        if (!IsAudioPath(n))
                            continue;

                        Add(n, new DspClipSettings
                        {
                            SndLvl = DefaultSndLvl(n),
                            Dry = LooksDry(n),
                            ChanPreset = 0,
                            Omni = false,
                        });
                    }
                }
            }

            SoundsManager sm = SoundsManager.Instance;

            if (sm != null && sm.Entries != null)
            {
                foreach (KeyValuePair<string, SoundsManager.SoundscriptEntry> kv in sm.Entries)
                {
                    SoundsManager.SoundscriptEntry entry = kv.Value;

                    if (entry == null)
                        continue;

                    float sndlvl = SourceSndLvl.Parse(entry.SoundLevel);

                    if (sndlvl == SourceSndLvl.Norm && !string.IsNullOrEmpty(entry.Channel))
                    {
                        if (string.IsNullOrEmpty(entry.SoundLevel))
                            sndlvl = DefaultSndLvlForChannel(entry.Channel);
                    }

                    DspClipSettings s = new DspClipSettings
                    {
                        SndLvl = sndlvl,
                        Dry = LooksDry(kv.Key),
                        ChanPreset = 0,
                        Omni = false,
                    };

                    Add(kv.Key, s);

                    if (entry.Waves == null)
                        continue;

                    for (int i = 0; i < entry.Waves.Count; i++)
                    {
                        string wave = entry.Waves[i];

                        if (string.IsNullOrEmpty(wave))
                            continue;

                        DspClipSettings ws = s;

                        string path = StripWavePrefix(wave, ref ws);
                        ws.Dry |= LooksDry(path);
                        Add(path, ws, true);
                    }
                }
            }

            Built = true;

            Log.Info("[SourceDsp] clip dsp table holds " + Settings.Count + " entries");
        }

        private static bool IsAudioPath(string n)
        {
            return n.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
                || n.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)
                || n.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)
                || n.EndsWith(".aiff", StringComparison.OrdinalIgnoreCase)
                || n.EndsWith(".aif", StringComparison.OrdinalIgnoreCase);
        }

        private const string WavePrefixChars = "*#)^@<>({}!~";

        private static string StripWavePrefix(string wave, ref DspClipSettings s)
        {
            int i = 0;

            while (i < wave.Length && WavePrefixChars.IndexOf(wave[i]) >= 0)
            {
                switch (wave[i])
                {
                    case '#': s.Dry = true; break;
                    case '<': s.Directional = true; break;
                    case '@': s.Omni = true; break;
                }

                i++;
            }

            return i > 0 ? wave.Substring(i) : wave;
        }

        private static void Add(string name, DspClipSettings s, bool scripted = false)
        {
            if (string.IsNullOrEmpty(name))
                return;

            if (!Settings.ContainsKey(name))
                ClipNames.Add(name);

            Settings[name] = s;

            int slash = name.LastIndexOfAny(new[] { '/', '\\' });

            if (slash >= 0 && slash + 1 < name.Length)
            {
                string bare = name.Substring(slash + 1);

                int dot = bare.LastIndexOf('.');
                if (dot > 0)
                    bare = bare.Substring(0, dot);

                // clips only know their bare name, so a soundscript has to win it back off the bundle listing.
                bool known = Settings.ContainsKey(bare);
                if (!known) ClipNames.Add(bare);
                if (!known || scripted && !Scripted.Contains(bare)) Settings[bare] = s;
                if (scripted) Scripted.Add(bare);
            }
        }

        internal static DspClipSettings Get(string clipName)
        {
            if (!string.IsNullOrEmpty(clipName) && Settings.TryGetValue(clipName, out DspClipSettings s))
                return s;

            return DspClipSettings.Default;
        }

        internal static DspClipSettings Get(AudioClip clip) => Get(clip != null ? clip.name : null);

        internal static bool TryGet(string clipName, out DspClipSettings s)
        {
            s = DspClipSettings.Default;

            return !string.IsNullOrEmpty(clipName) && Settings.TryGetValue(clipName, out s);
        }

        internal static void Set(string clipName, DspClipSettings s) => Add(clipName, s);
    }
}
