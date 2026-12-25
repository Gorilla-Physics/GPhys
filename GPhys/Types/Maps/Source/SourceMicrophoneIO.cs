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

namespace GPhys.Types.Maps.Source
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using UnityEngine;

    internal sealed partial class SourceEntityIO
    {
        // server/soundent.h:30-54 and server/envmicrophone.h:16-22. impact isn't the same bit in both masks.
        private const int CombatNoise = 1, WorldNoise = 2, PlayerNoise = 4, ImpactNoise = 16, BlastNoise = 0x02000000;
        private const int SwallowRouted = 16, IgnoreNonAttenuated = 64;
        private static event Action<Vector3, Transform, int, float, float> MapNoise;
        private readonly List<Microphone> microphones = new();
        private readonly List<(Vector3 At, GameObject Owner, int Kind, float Radius, float Until)> noises = new();
        private readonly List<(AudioSource Original, AudioSource Copy)> relays = new();
        private readonly HashSet<AudioSource> pausedRelays = new(), mutedVoices = new();
        private Action releaseAudioEvents;

        private sealed class Microphone
        {
            internal Actor Actor, Target, Filter;
            internal string Speaker;
            internal int Mask, Preset;
            internal float Sensitivity, Smooth, Range, Next, Level;
            internal bool Routing, Activated;
            internal AudioSource Last;
        }

        // server/envmicrophone.cpp:74-151. a missing target measures at the microphone itself.
        private void BindMicrophone(Actor actor)
        {
            var keys = actor.Entity.Keys;
            int flags = (int)actor.Entity.SpawnFlags;
            int mask = (int)keys.Number("SoundMask") | (flags & (CombatNoise | WorldNoise | PlayerNoise));
            if ((flags & 8) != 0) mask |= ImpactNoise;
            if ((flags & 32) != 0) mask |= BlastNoise;
            float sensitivity = keys.Number("Sensitivity");
            microphones.Add(new Microphone
            {
                Actor = actor, Mask = mask, Speaker = keys.Get("SpeakerName"),
                Preset = (int)keys.Number("speaker_dsp_preset"), Range = keys.Number("MaxRange"),
                Sensitivity = sensitivity == 0 ? 1 : Mathf.Min(10, sensitivity),
                Smooth = Mathf.Clamp(keys.Number("SmoothFactor"), 0, .9f)
            });
        }

        private void ActivateMicrophones()
        {
            foreach (var mic in microphones)
            {
                var actor = mic.Actor;
                if (mic.Activated || actor.TemplateOnly || actor.Removed) continue;
                mic.Target = Find(actor.Entity.Keys.Get("target"));
                mic.Filter = Find(actor.Entity.Keys.Get("ListenFilter"));
                mic.Activated = true;
                mic.Next = Time.time + .1f;
                if (releaseAudioEvents != null) continue;
                MapNoise += RecordNoise;
                releaseAudioEvents = SourceGameHooks.ListenForMapAudio(OnMovementSound, OnNpcAudio);
            }
        }

        private void ReleaseMicrophones()
        {
            if (releaseAudioEvents != null) MapNoise -= RecordNoise;
            releaseAudioEvents?.Invoke();
            releaseAudioEvents = null;
            foreach (var pair in relays) StopRelay(pair.Copy);
            relays.Clear();
            foreach (var voice in mutedVoices)
                if (voice) voice.mute = false;
            mutedVoices.Clear();
        }

        // server/envmicrophone.cpp:199-240,369-378. changing the name invalidates the old speaker.
        private bool MicrophoneInput(Actor actor, string input, string parameter)
        {
            if (actor.Entity.Kind != "env_microphone") return false;
            var mic = microphones.Find(item => item.Actor == actor);
            if (mic == null) return false;
            switch (input)
            {
                case "enable":
                    if (!actor.Enabled) mic.Next = Time.time + .1f;
                    actor.Enabled = true;
                    return true;
                case "disable": case "kill": case "killhierarchy":
                    actor.Enabled = false;
                    StopRelay(mic.Last);
                    mic.Last = null;
                    return input == "disable";
                case "setspeakername":
                    mic.Speaker = parameter;
                    mic.Last = null;
                    return true;
                default: return false;
            }
        }

        // server/hl2/weapon_pistol.cpp:238, soundent.h:88-90 and shared/baseentity_shared.cpp:1853.
        internal static void WeaponNoise(Vector3 at, Transform owner, bool impact) =>
            MapNoise?.Invoke(at, owner, impact ? ImpactNoise : CombatNoise, impact ? 200 : 1500, impact ? .5f : .2f);

        internal void OnNpcAudio(AudioSource source, AudioClip clip, float volume, bool oneShot)
        {
            if (!source || !clip || !isActiveAndEnabled || source.spatialBlend <= 0) return;
            var npc = source.GetComponentInParent<GPhys.Abstracts.GNPC>();
            if (!npc || !npcActors.TryGetValue(npc, out var actor) || actor.Removed) return;
            foreach (var pair in relays)
                if (pair.Copy == source) return;
            foreach (var scene in playingScenes.Values)
                if (scene.Voices.ContainsValue(source)) return;
            if (mutedVoices.Remove(source)) source.mute = false;
            if (source.mute) return;
            if (!oneShot) StopRelays(source);
            if (RouteSound(npc.gameObject, source, clip, 80, volume, oneShot))
            {
                source.mute = true;
                mutedVoices.Add(source);
            }
        }

        private void OnMovementSound(Vector3 at)
        {
            if (!currentPlayer) return;
            RecordNoise(at, currentPlayer.transform, PlayerNoise, 512, .2f);
        }

        private void RecordNoise(Vector3 at, Transform owner, int kind, float radius, float duration)
        {
            if (microphones.Count == 0 || !isActiveAndEnabled) return;
            noises.Add((at, owner ? owner.gameObject : null, kind, radius, Time.time + duration));
        }

        private static Transform MapActorTransform(Actor actor) =>
            actor == null || actor.Removed || !actor.Object ? null : actor.Npc ? actor.Npc.transform : actor.Object.transform;

        private bool Measure(Microphone mic, Vector3 at, GameObject owner, out float distance)
        {
            var target = MapActorTransform(mic.Target);
            distance = Vector3.Distance(at, (target ? target : mic.Actor.Object.transform).position) / SourceBsp.Units;
            if (distance != 0 && mic.Range != 0 && distance > mic.Range) return false;
            if (mic.Filter == null || mic.Filter.Removed) return true;
            return owner && MatchesFilter(mic.Filter, owner, ActorOf(owner), IsLocalPlayer(owner));
        }

        // server/envmicrophone.cpp:244-290,381-432. soundent polling is independent of speaker routing.
        internal void UpdateMicrophones(float now)
        {
            if (microphones.Count == 0) return;
            for (int i = relays.Count - 1; i >= 0; i--)
            {
                var (original, copy) = relays[i];
                if (original && copy && (pausedRelays.Contains(original) || copy.isPlaying && (!copy.loop || original.isPlaying))) continue;
                StopRelay(copy);
                relays.RemoveAt(i);
            }
            for (int i = noises.Count - 1; i >= 0; i--)
                if (noises[i].Until <= now) noises.RemoveAt(i);
            int count = microphones.Count;
            for (int i = 0; i < count; i++)
            {
                var mic = microphones[i];
                var actor = mic.Actor;
                if (!mic.Activated || !actor.Enabled || actor.Removed || !actor.Object || now < mic.Next) continue;
                mic.Next = now + .1f;
                float peak = 0;
                foreach (var sound in noises)
                {
                    if ((mic.Mask & sound.Kind) == 0 || !Measure(mic, sound.At, sound.Owner, out float distance)) continue;
                    float radius = sound.Radius * mic.Sensitivity;
                    if (distance == 0) peak = 1;
                    else if (distance <= radius) peak = Mathf.Max(peak, 1 - distance / radius);
                }
                if (peak > 0) Fire(actor, "OnHeardSound", actor.Object);
                if (actor.Removed || peak == mic.Level) continue;
                mic.Level = Mathf.Abs(peak - mic.Level) < .005f ? peak : Mathf.Lerp(peak, mic.Level, mic.Smooth);
                Fire(actor, "SoundLevel", actor.Object, mic.Level.ToString("R", CultureInfo.InvariantCulture));
            }
        }

        // server/envmicrophone.cpp:291-361,438-519,522. only the original sound enters this path.
        internal bool RouteSound(GameObject owner, AudioSource source, AudioClip clip, float db,
            float volume = 1, bool oneShot = false)
        {
            if (!source || !clip || source.volume <= 0 || volume <= 0) return false;
            bool swallow = false;
            for (int i = microphones.Count - 1; i >= 0; i--)
            {
                var mic = microphones[i];
                var actor = mic.Actor;
                if (!mic.Activated || mic.Routing || !actor.Enabled || actor.Removed || !actor.Object ||
                    mic.Speaker.Length == 0 || db == 0 && actor.Entity.HasFlag(IgnoreNonAttenuated) ||
                    !Measure(mic, source.transform.position, owner, out float distance)) continue;
                var speaker = mic.Speaker.Equals("!player", StringComparison.OrdinalIgnoreCase) ?
                    SoundListener : MapActorTransform(Find(mic.Speaker));
                if (!speaker)
                {
                    mic.Speaker = string.Empty;
                    continue;
                }
                var obj = new GameObject("map speaker");
                obj.transform.SetParent(speaker, false);
                var copy = obj.AddComponent<AudioSource>();
                copy.playOnAwake = false;
                copy.clip = clip;
                copy.pitch = source.pitch;
                copy.loop = !oneShot && source.loop;
                copy.volume = source.volume * volume * SoundGain(db, distance);
                SetLevel(copy, db);
                if (mic.Preset != 0) SourceGameHooks.SpeakerDsp(copy, mic.Preset);
                mic.Last = copy;
                relays.Add((source, copy));
                mic.Routing = true;
                try
                {
                    copy.Play();
                    Fire(actor, "OnRoutedSound", actor.Object);
                    swallow |= actor.Entity.HasFlag(SwallowRouted);
                }
                finally { mic.Routing = false; }
            }
            return swallow;
        }

        private static void StopRelay(AudioSource copy)
        {
            if (!copy) return;
            copy.Stop();
            Destroy(copy.gameObject);
        }

        private void StopRelays(AudioSource source)
        {
            pausedRelays.Remove(source);
            for (int i = relays.Count - 1; i >= 0; i--)
            {
                if (relays[i].Original != source) continue;
                StopRelay(relays[i].Copy);
                relays.RemoveAt(i);
            }
        }

        private void PauseRelays(AudioSource source, bool paused)
        {
            if (paused) pausedRelays.Add(source);
            else pausedRelays.Remove(source);
            foreach (var pair in relays)
            {
                if (pair.Original != source || !pair.Copy) continue;
                if (paused) pair.Copy.Pause();
                else pair.Copy.UnPause();
            }
        }
    }
}
