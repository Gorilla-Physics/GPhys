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
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    // sits next to the audio source of anything in the "Music" mix group.
    internal sealed class SourceSong : MonoBehaviour
    {
        internal string Wave;
        internal float Volume;
        internal bool Dry;
        private AudioSource speaker;

        // soundmixers.txt, Music .81 against .72 for everything else. nothing else of ours gets turned down, so this one goes up.
        internal const float Mix = .81f / .72f;

        private void Awake() => speaker = GetComponent<AudioSource>();
        private void Update() => Apply();
        internal void Apply() => speaker.volume = Mathf.Clamp01(Volume * Mix * SourceGameHooks.MusicVolume);
    }

    internal sealed partial class SourceEntityIO
    {
        private static Logic AmbientLogic(string kind) => kind == "ambient_generic" ? new Ambient() : null;

        internal readonly struct Song
        {
            internal readonly string Wave;
            internal readonly float Time, Volume;
            internal Song(string wave, float time, float volume) { Wave = wave; Time = time; Volume = volume; }
        }

        private readonly List<SourceSong> restored = new();

        // snd_dma.cpp S_GetCurrentlyPlayingMusic. only the '#' ones that don't loop count.
        internal List<Song> PlayingSongs()
        {
            var songs = new List<Song>();
            foreach (var song in GetComponentsInChildren<SourceSong>())
                if (song.Dry && song.TryGetComponent<AudioSource>(out var speaker) && speaker.isPlaying && !speaker.loop)
                    songs.Add(new Song(song.Wave, speaker.time, song.Volume));
            return songs;
        }

        // S_RestartSong. it belongs to the world now, nobody can stop it until somebody plays the same one again.
        internal void RestartSongs(List<Song> songs)
        {
            if (songs == null) return;
            foreach (var song in songs)
            {
                var clip = loadSound?.Invoke(song.Wave);
                if (!clip || song.Time >= clip.length) continue;
                var speaker = NewSpeaker(transform, clip, song.Wave, 0f);
                var track = speaker.GetComponent<SourceSong>();
                track.Volume = song.Volume;
                track.Apply();
                speaker.Play();
                speaker.time = song.Time;
                restored.Add(track);
            }
        }

        private AudioSource AdoptSong(AudioClip clip)
        {
            for (int i = restored.Count - 1; i >= 0; i--)
            {
                if (!restored[i] || !restored[i].TryGetComponent<AudioSource>(out var speaker) || !speaker.isPlaying)
                {
                    restored.RemoveAt(i);
                    continue;
                }
                if (speaker.clip != clip) continue;
                restored.RemoveAt(i);
                return speaker;
            }
            return null;
        }

        private static bool IsDry(string wave) =>
            wave.Substring(0, wave.Length - wave.TrimStart(SourceContent.SoundChars).Length).Contains('#');

        private static AudioSource NewSpeaker(Transform on, AudioClip clip, string wave, float level)
        {
            var obj = new GameObject("ambient " + clip.name);
            obj.transform.SetParent(on, false);
            var speaker = obj.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.clip = clip;
            speaker.loop = SourceGeometry.Loops(clip);
            SetLevel(speaker, level);
            // "bypasses dsp fx".
            if (IsDry(wave)) speaker.bypassEffects = speaker.bypassListenerEffects = speaker.bypassReverbZones = true;
            if (wave.IndexOf("music/", StringComparison.OrdinalIgnoreCase) < 0) return speaker;
            var song = obj.AddComponent<SourceSong>();
            song.Wave = wave;
            song.Dry = IsDry(wave);
            speaker.priority = 0;
            return speaker;
        }

        // sound.cpp CAmbientGeneric. every bit of hl2's music is one of these, there is no music system.
        internal sealed class Ambient : Logic
        {
            private const uint Everywhere = 1, StartSilent = 16, NotLooping = 32;
            private const int UpdateRate = 5;

            // pitchrun, pitchstart, spinup, spindown, volrun, volstart, fadein, fadeout, lfotype, lforate, lfomodpitch, lfomodvol, cspinup
            private static readonly int[][] Presets =
            {
                new[] { 255, 75, 95, 95, 10, 1, 50, 95, 0, 0, 0, 0, 0 },
                new[] { 255, 85, 70, 88, 10, 1, 20, 88, 0, 0, 0, 0, 0 },
                new[] { 255, 100, 50, 75, 10, 1, 10, 75, 0, 0, 0, 0, 0 },
                new[] { 100, 100, 0, 0, 10, 1, 90, 90, 0, 0, 0, 0, 0 },
                new[] { 100, 100, 0, 0, 10, 1, 80, 80, 0, 0, 0, 0, 0 },
                new[] { 100, 100, 0, 0, 10, 1, 50, 70, 0, 0, 0, 0, 0 },
                new[] { 100, 100, 0, 0, 5, 1, 40, 50, 1, 50, 0, 10, 0 },
                new[] { 100, 100, 0, 0, 5, 1, 40, 50, 1, 150, 0, 10, 0 },
                new[] { 100, 100, 0, 0, 5, 1, 40, 50, 1, 750, 0, 10, 0 },
                new[] { 128, 100, 50, 75, 10, 1, 30, 40, 2, 8, 20, 0, 0 },
                new[] { 128, 100, 50, 75, 10, 1, 30, 40, 2, 25, 20, 0, 0 },
                new[] { 128, 100, 50, 75, 10, 1, 30, 40, 2, 70, 20, 0, 0 },
                new[] { 50, 50, 0, 0, 10, 1, 20, 50, 0, 0, 0, 0, 0 },
                new[] { 70, 70, 0, 0, 10, 1, 20, 50, 0, 0, 0, 0, 0 },
                new[] { 90, 90, 0, 0, 10, 1, 20, 50, 0, 0, 0, 0, 0 },
                new[] { 120, 120, 0, 0, 10, 1, 20, 50, 0, 0, 0, 0, 0 },
                new[] { 180, 180, 0, 0, 10, 1, 20, 50, 0, 0, 0, 0, 0 },
                new[] { 255, 255, 0, 0, 10, 1, 20, 50, 0, 0, 0, 0, 0 },
                new[] { 200, 75, 90, 90, 10, 1, 50, 90, 2, 100, 20, 0, 0 },
                new[] { 255, 75, 97, 90, 10, 1, 50, 90, 1, 40, 50, 0, 0 },
                new[] { 100, 100, 0, 0, 10, 1, 30, 50, 3, 15, 20, 0, 0 },
                new[] { 160, 160, 0, 0, 10, 1, 50, 50, 3, 500, 25, 0, 0 },
                new[] { 255, 75, 88, 0, 10, 1, 40, 0, 0, 0, 0, 0, 5 },
                new[] { 200, 20, 95, 70, 10, 1, 70, 70, 3, 20, 50, 0, 0 },
                new[] { 180, 100, 50, 60, 10, 1, 40, 60, 2, 90, 100, 100, 0 },
                new[] { 60, 60, 0, 0, 10, 1, 40, 70, 3, 80, 20, 50, 0 },
                new[] { 128, 90, 10, 10, 10, 1, 20, 40, 1, 5, 10, 20, 0 }
            };

            private int pitchRun, pitchStart, spinUp, spinDown, volRun, volStart, fadeIn, fadeOut;
            private int lfoType, lfoRate, lfoPitch, lfoVolume, countUp;
            private int spinUpSaved, spinDownSaved, fadeInSaved, fadeOutSaved;
            private int pitch, pitchFraction, volume, volumeFraction, lfoFraction, lfoMultiplier, count;
            private bool active, looping;
            private float level, next = float.PositiveInfinity;
            private string message;
            private GameObject source;
            private SourceContent.SoundScript script;

            internal bool Playing => Actor.Sound && Actor.Sound.isPlaying;
            private string[] Waves => script == null ? new[] { message } : script.Waves;

            private int Whole(string key, int most)
            {
                string text = Keys.Get(key).Trim();
                int end = 0;
                while (end < text.Length && (char.IsDigit(text[end]) || end == 0 && text[end] is '-' or '+')) end++;
                return int.TryParse(text.Substring(0, end), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value) ? Mathf.Clamp(value, 0, most) : 0;
            }

            private int Ramp(string key) => Whole(key, 100) is > 0 and var value ? (101 - value) * 64 : 0;
            private static int Seconds(float seconds) => seconds > 0f ? (int)((100 << 8) / (Mathf.Min(seconds, 100f) * UpdateRate)) : 0;

            internal override void Spawn()
            {
                message = Keys.Get("message").Replace('\\', '/');
                script = Map.soundScript?.Invoke(message);
                float radius = Number("radius");
                level = radius > 0f && !HasFlag(Everywhere) ? (int)(40f + 20f * Mathf.Log10(radius / 36f)) : 0f;
                pitchRun = Keys.Get("pitch").Length == 0 ? 100 : Whole("pitch", 255);
                pitchStart = Whole("pitchstart", 255);
                spinUpSaved = Ramp("spinup");
                spinDownSaved = Ramp("spindown");
                volStart = Whole("volstart", 10) * 10;
                fadeInSaved = Whole("fadeinsecs", 100) is > 0 and var rise ? Seconds(rise) : Ramp("fadein");
                fadeOutSaved = Whole("fadeoutsecs", 100) is > 0 and var fall ? Seconds(fall) : Ramp("fadeout");
                lfoType = Whole("lfotype", int.MaxValue) is <= 4 and var shape ? shape : 2;
                lfoRate = Whole("lforate", 1000) * 256;
                lfoPitch = Whole("lfomodpitch", 100);
                lfoVolume = Whole("lfomodvol", 100);
                countUp = Whole("cspinup", 100);
                looping = !HasFlag(NotLooping);
                active = looping && !HasFlag(StartSilent);
                Reset();
                // PrecacheScriptSound, so the first note doesn't come with a hitch.
                foreach (string wave in Waves)
                    if (wave.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) Map.loadSound?.Invoke(wave);
            }

            // InitModulationParms.
            private void Reset()
            {
                volRun = Keys.Get("health").Length == 0 ? 100 : Mathf.Clamp((int)Number("health") * 10, 0, 100);
                int preset = Whole("preset", int.MaxValue);
                if (preset > 0 && preset <= Presets.Length)
                {
                    static int Fix(int value) => value > 0 ? (101 - value) * 64 : 0;
                    var row = Presets[preset - 1];
                    pitchRun = row[0];
                    pitchStart = row[1];
                    spinUpSaved = Fix(row[2]);
                    spinDownSaved = Fix(row[3]);
                    volRun = row[4] * 10;
                    volStart = row[5] * 10;
                    fadeInSaved = Fix(row[6]);
                    fadeOutSaved = Fix(row[7]);
                    lfoType = row[8];
                    lfoRate = row[9] * 256;
                    lfoPitch = row[10];
                    lfoVolume = row[11];
                    countUp = row[12];
                }
                fadeIn = fadeInSaved;
                fadeOut = 0;
                volume = fadeIn != 0 ? volStart : volRun;
                spinUp = spinUpSaved;
                spinDown = 0;
                pitch = spinUp != 0 ? pitchStart : pitchRun;
                if (pitch == 0) pitch = 100;
                pitchFraction = pitch << 8;
                volumeFraction = volume << 8;
                lfoFraction = 0;
                lfoRate = Mathf.Abs(lfoRate);
                count = 1;
                if (countUp != 0) pitchRun = Mathf.Min(255, pitchStart + (255 - pitchStart) / countUp);
            }

            internal override void Activate()
            {
                source = BodyObject(Map.Find(Keys.Get("SourceEntityName")));
                if (!source) source = Actor.Object;
                if (!active) return;
                if (volume > 0) Change(true, true);
                Think(.1f);
            }

            private void Think(float wait) => next = Time.time + wait;

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                TryNumber(parameter, out float number);
                switch (input)
                {
                    case "playsound":
                        if (active) return true;
                        Stop();
                        Toggle();
                        return true;
                    case "stopsound":
                        if (active) Toggle();
                        return true;
                    case "togglesound":
                        Toggle();
                        return true;
                    case "pitch":
                        pitch = Mathf.Clamp((int)number, 0, 255);
                        Change(false, true);
                        return true;
                    case "volume":
                        volume = Mathf.Clamp(Mathf.RoundToInt(number * 10f), 0, 100);
                        volumeFraction = volume << 8;
                        Change(true, false);
                        return true;
                    case "fadein":
                        fadeOut = 0;
                        fadeIn = Seconds(number);
                        Think(.1f);
                        return true;
                    case "fadeout":
                        fadeIn = 0;
                        fadeOut = Seconds(number);
                        Think(.1f);
                        return true;
                }
                return false;
            }

            private void Toggle()
            {
                if (!active)
                {
                    if (looping) active = true;
                    else Stop();
                    Reset();
                    Start(false, false);
                    Think(.1f);
                    return;
                }
                if (countUp != 0)
                {
                    // every poke makes it spin faster. it never actually turns off.
                    if (count > countUp) return;
                    count++;
                    spinUp = spinUpSaved;
                    spinDown = 0;
                    pitchRun = Mathf.Min(255, pitchStart + (255 - pitchStart) / countUp * count);
                    Think(.1f);
                    return;
                }
                active = false;
                if (spinDownSaved == 0 && fadeOutSaved == 0)
                {
                    Stop();
                    return;
                }
                spinDown = spinDownSaved;
                spinUp = 0;
                fadeOut = fadeOutSaved;
                fadeIn = 0;
                Think(.1f);
            }

            private void Stop()
            {
                if (!Actor.Sound) return;
                Map.StopRelays(Actor.Sound);
                Actor.Sound.Stop();
            }

            // a sound script brings its own volume and pitch, until somebody changes them. then the entity's count.
            private void Start(bool ownVolume, bool ownPitch)
            {
                string wave = Waves[UnityEngine.Random.Range(0, Waves.Length)];
                var clip = Map.loadSound?.Invoke(wave);
                if (!clip)
                {
                    if (wave.Contains("music/", StringComparison.OrdinalIgnoreCase)) Log.Warn($"[Source] {Keys.Get("targetname")} wants {message}, but there's no such song.");
                    return;
                }
                float loud = ownVolume || script == null ? volume * .01f : SourceSoundscapes.Roll(script.Volume);
                float speed = ownPitch || script == null ? pitch : SourceSoundscapes.Roll(script.Pitch);
                float db = script == null ? level : (int)SourceSoundscapes.Roll(script.Level);
                if (IsDry(wave) && !SourceGeometry.Loops(clip) && Map.AdoptSong(clip) is { } old)
                {
                    if (Actor.Sound) Destroy(Actor.Sound.gameObject);
                    Actor.Sound = old;
                    Set(loud, speed);
                    return;
                }
                if (!Actor.Sound) Actor.Sound = NewSpeaker(db > 0f && source ? source.transform : Map.transform, clip, wave, db);
                Actor.Sound.clip = clip;
                Actor.Sound.loop = SourceGeometry.Loops(clip);
                Map.StopRelays(Actor.Sound);
                Set(loud, speed);
                Actor.Sound.mute = Map.RouteSound(source ? source : Actor.Object, Actor.Sound, clip, db);
                // a script or a relay up the chain can kill us while we're busy telling them.
                if (Actor.Sound) Actor.Sound.Play();
            }

            private void Set(float? loud, float? speed)
            {
                if (speed.HasValue) Actor.Sound.pitch = Mathf.Clamp(speed.Value * .01f, .01f, 3f);
                if (!loud.HasValue) return;
                if (Actor.Sound.TryGetComponent<SourceSong>(out var song))
                {
                    song.Volume = loud.Value;
                    song.Apply();
                }
                else Actor.Sound.volume = Mathf.Clamp01(loud.Value);
            }

            // S_AlterChannel, and if there's nothing to alter it just starts. yes, turning the volume up counts as playing it.
            private void Change(bool ownVolume, bool ownPitch) => Change(ownVolume, ownPitch, volume, pitch);

            private void Change(bool ownVolume, bool ownPitch, int loud, int speed)
            {
                if (Playing)
                {
                    Set(ownVolume ? loud * .01f : null, ownPitch ? speed : null);
                    return;
                }
                (int keptVolume, int keptPitch) = (volume, pitch);
                (volume, pitch) = (loud, speed);
                Start(ownVolume, ownPitch);
                (volume, pitch) = (keptVolume, keptPitch);
            }

            // RampThink, five times a second.
            internal override void Tick()
            {
                if (Time.time < next) return;
                next = float.PositiveInfinity;
                if (spinUp == 0 && spinDown == 0 && fadeIn == 0 && fadeOut == 0 && lfoType == 0) return;
                int speed = pitch, loud = volume;
                bool changed = false, pitched = false, louder = false;
                if (spinUp != 0 || spinDown != 0)
                {
                    int before = pitchFraction >> 8;
                    pitchFraction += spinUp > 0 ? spinUp : -spinDown;
                    speed = pitchFraction >> 8;
                    if (speed > pitchRun)
                    {
                        speed = pitchRun;
                        spinUp = 0;
                    }
                    if (speed < pitchStart)
                    {
                        pitch = pitchStart;
                        spinDown = 0;
                        Stop();
                        return;
                    }
                    pitch = speed = Mathf.Clamp(speed, 1, 255);
                    changed |= before != speed;
                    pitched = true;
                }
                if (fadeIn != 0 || fadeOut != 0)
                {
                    int before = volumeFraction >> 8;
                    volumeFraction += fadeIn > 0 ? fadeIn : -fadeOut;
                    loud = volumeFraction >> 8;
                    if (loud > volRun)
                    {
                        loud = volRun;
                        volumeFraction = loud << 8;
                        fadeIn = 0;
                    }
                    if (loud < volStart)
                    {
                        volume = volStart;
                        volumeFraction = volume << 8;
                        fadeOut = 0;
                        Stop();
                        return;
                    }
                    if (loud is > 100 or < 1)
                    {
                        loud = Mathf.Clamp(loud, 1, 100);
                        volumeFraction = loud << 8;
                    }
                    volume = loud;
                    changed |= before != loud;
                    louder = true;
                }
                if (lfoType != 0) Wobble(ref speed, ref loud, ref changed, ref pitched, ref louder);
                if (changed) Change(louder, pitched, loud, speed);
                Think(1f / UpdateRate);
            }

            private void Wobble(ref int speed, ref int loud, ref bool changed, ref bool pitched, ref bool louder)
            {
                if (lfoFraction > 0x6fffffff) lfoFraction = 0;
                lfoFraction += lfoRate;
                int at = lfoFraction >> 8;
                if (lfoFraction < 0)
                {
                    lfoFraction = at = 0;
                    lfoRate = Mathf.Abs(lfoRate);
                }
                else if (at > 255)
                {
                    at = 255;
                    lfoFraction = 255 << 8;
                    lfoRate = -Mathf.Abs(lfoRate);
                }
                if (lfoType == 1) lfoMultiplier = at < 128 ? 255 : 0;
                else if (lfoType != 3) lfoMultiplier = at;
                else if (at == 255) lfoMultiplier = UnityEngine.Random.Range(0, 256);
                if (lfoPitch != 0)
                {
                    int before = speed;
                    speed = Mathf.Clamp(speed + (lfoMultiplier - 128) * lfoPitch / 100, 1, 255);
                    changed |= before != speed;
                    pitched = true;
                }
                if (lfoVolume != 0)
                {
                    int before = loud;
                    loud = Mathf.Clamp(loud + (lfoMultiplier - 128) * lfoVolume / 100, 0, 100);
                    changed |= before != loud;
                    louder = true;
                }
            }

            internal override void Removed()
            {
                if (!Actor.Sound) return;
                var speaker = Actor.Sound;
                if (Map.closing) return;
                Map.StopRelays(speaker);
                // UpdateOnRemove only stops the ones that count as on. a song that was just played outlives whoever played it.
                if (active || !speaker.isPlaying || speaker.loop)
                {
                    Destroy(speaker.gameObject);
                    return;
                }
                Actor.Sound = null;
                speaker.transform.SetParent(Map.transform, true);
                Destroy(speaker.gameObject, (speaker.clip.length - speaker.time) / Mathf.Max(.01f, speaker.pitch) + .5f);
            }
        }
    }
}
