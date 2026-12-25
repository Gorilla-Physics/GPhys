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
    using GPhys.Abstracts;
    using UnityEngine;
    using static SourceSoundscapes;

    internal sealed partial class SourceEntityIO
    {
        private Func<SourceSoundscapes> soundScripts;
        private Func<string, SourceContent.SoundScript> soundScript;
        internal void BindAudio(Func<SourceSoundscapes> scripts, Func<string, AudioClip> sounds, Func<string, SourceContent.SoundScript> script = null)
        {
            soundScript = script;
            soundScripts = scripts;
            loadSound = sounds;
        }

        private SourceSoundscapes soundBank;
        private readonly List<Actor> soundscapes = new(), touchedSounds = new();
        private readonly Dictionary<Actor, Actor> soundProxies = new();
        private readonly RaycastHit[] soundHits = new RaycastHit[32];
        private readonly Vector3?[] soundPositions = new Vector3?[8];
        private readonly List<SoundLoop> soundLoops = new();
        private readonly List<Layer> randomSounds = new();
        internal Actor ActiveSoundscape { get; private set; }

        private sealed class SoundLoop
        {
            internal AudioSource Source;
            internal bool Spatial;
            internal float Target;
        }

        private static bool IsSoundscape(string kind) =>
            kind is "env_soundscape" or "env_soundscape_proxy" or "env_soundscape_triggerable";

        // server/soundscape.cpp:38-59, a proxy borrows the script and eight local names, not the radius.
        private void ActivateSoundscapes(IEnumerable<Actor> group)
        {
            if (soundscapes.Count == 0 || soundScripts == null) return;
            soundBank ??= soundScripts();
            foreach (var actor in group)
            {
                if (actor.TemplateOnly || actor.Removed || actor.Entity.Kind != "env_soundscape_proxy") continue;
                var main = Find(actor.Entity.Keys.Get("MainSoundscapeName"));
                if (main != null && IsSoundscape(main.Entity.Kind)) soundProxies[actor] = main;
            }
        }

        private bool SoundscapeInput(Actor actor, string input)
        {
            if (!IsSoundscape(actor.Entity.Kind)) return false;
            switch (input)
            {
                case "enable": actor.Enabled = true; return true;
                case "disable": actor.Enabled = false; return true;
                case "toggleenabled": actor.Enabled = !actor.Enabled; return true;
                default: return false;
            }
        }

        private Transform SoundListener
        {
            get
            {
                var listener = SourceGameHooks.SoundListener;
                if (listener) return listener;
                return currentPlayer ? currentPlayer.transform : GNPC.GlobalGorillaTransform;
            }
        }

        // server/soundscape_system.cpp:323-361 and soundscape.cpp:245-295. ties keep the incumbent.
        internal void SelectSoundscape(Vector3 ear)
        {
            float closest = float.PositiveInfinity;
            Actor selected = null;
            if (ActiveSoundscape != null) Consider(ActiveSoundscape);
            foreach (var actor in soundscapes)
                if (actor != ActiveSoundscape) Consider(actor);
            if (selected != null && selected != ActiveSoundscape) PlaySoundscape(selected);

            void Consider(Actor actor)
            {
                if (!actor.Enabled || actor.Removed || actor.TemplateOnly || !actor.Object) return;
                Vector3 origin = actor.Object.transform.position;
                Vector3 delta = ear - origin;
                float distance = delta.magnitude;
                float radius = actor.Entity.Keys.Number("radius");
                if (distance >= closest || radius != -1 && distance >= radius * SourceBsp.Units) return;
                if (distance > .0001f)
                {
                    var ray = new Ray(origin, delta / distance);
                    if (WaterPhysics?.BlocksSound(ray, distance) == true) return;
                    int count = Physics.RaycastNonAlloc(ray, soundHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < count; i++)
                    {
                        var collider = soundHits[i].collider;
                        if (collider.attachedRigidbody || FireTraceBlocked(collider, currentPlayer)) continue;
                        return;
                    }
                }
                closest = distance;
                selected = actor;
            }
        }

        // server/soundscape.cpp:417-452. on exit the previous trigger wins.
        private void TouchSoundscape(Actor trigger, bool entering)
        {
            var actor = Find(trigger.Entity.Keys.Get("soundscape"));
            if (actor?.Entity.Kind != "env_soundscape_triggerable") return;
            touchedSounds.Remove(actor);
            if (entering) touchedSounds.Insert(0, actor);
            touchedSounds.RemoveAll(item => item.Removed || !item.Object);
            if (touchedSounds.Count != 0) PlaySoundscape(touchedSounds[0]);
        }

        // server/soundscape.cpp:212-233 and client/c_soundscape.cpp:555-626.
        private void PlaySoundscape(Actor actor)
        {
            bool same = ActiveSoundscape == actor;
            ActiveSoundscape = actor;
            var keys = (soundProxies.TryGetValue(actor, out var main) ? main : actor).Entity.Keys;
            if (!same && soundBank?.Resolve(keys.Get("soundscape")) is { } mix)
            {
                for (int i = 0; i < soundPositions.Length; i++)
                {
                    var anchor = Find(keys.Get("position" + i));
                    soundPositions[i] = anchor?.Object ? anchor.Object.transform.position : null;
                }
                SourceGameHooks.MapDsp(this, mix);
                foreach (var loop in soundLoops) loop.Target = 0;
                randomSounds.Clear();
                foreach (var layer in mix.Layers)
                {
                    int slot = layer.Position;
                    if (!layer.AroundListener && slot >= 0 && (slot >= soundPositions.Length || !soundPositions[slot].HasValue)) continue;
                    if (!layer.Random) PlayLayer(layer, null);
                    else
                    {
                        layer.Next = Time.time + .5f * Roll(layer.Time);
                        randomSounds.Add(layer);
                    }
                }
            }
            Fire(actor, "OnPlay", actor.Object);
        }

        // client/c_soundscape.cpp:835-847,1103-1145,1246-1289.
        private void PlayLayer(Layer layer, Transform ear)
        {
            float volume = Mathf.Clamp01(layer.Gain * Roll(layer.Volume));
            if (volume <= 0) return;
            string wave = layer.Waves[layer.Random ? UnityEngine.Random.Range(0, layer.Waves.Length) : 0];
            var clip = loadSound?.Invoke(wave);
            if (!clip) return;
            float pitch = Mathf.Clamp((int)Roll(layer.Pitch) * .01f, .01f, 3);
            bool spatial = layer.Position >= 0 || layer.AroundListener;
            if (!layer.Random)
            {
                for (int i = soundLoops.Count - 1; i >= 0; i--)
                {
                    var old = soundLoops[i];
                    if (old.Target != 0 || !old.Source || old.Spatial != spatial ||
                        old.Source.clip != clip || !Mathf.Approximately(old.Source.pitch, pitch)) continue;
                    if (spatial)
                    {
                        Vector3 point = soundPositions[layer.Position].Value;
                        if ((old.Source.transform.position - point).sqrMagnitude > .01f * SourceBsp.Units * SourceBsp.Units)
                        {
                            old.Source.Stop();
                            old.Source.transform.position = point;
                            old.Source.Play();
                        }
                        SetLevel(old.Source, Roll(layer.Level));
                    }
                    old.Target = volume;
                    return;
                }
            }

            var obj = new GameObject("soundscape " + wave);
            obj.transform.SetParent(transform, false);
            var audio = obj.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.clip = clip;
            audio.pitch = pitch;
            audio.loop = !layer.Random;
            audio.volume = layer.Random ? volume : spatial ? .05f : 0;
            if (spatial)
            {
                if (layer.AroundListener)
                {
                    float angle = UnityEngine.Random.value * 2 * Mathf.PI;
                    obj.transform.position = ear.position + (ear.right * Mathf.Cos(angle) + ear.forward * Mathf.Sin(angle)) *
                        (36 * SourceBsp.Units);
                }
                else obj.transform.position = soundPositions[layer.Position].Value;
                SetLevel(audio, Roll(layer.Level));
            }
            audio.Play();
            if (layer.Random) Destroy(obj, clip.length / pitch + .1f);
            else soundLoops.Add(new SoundLoop { Source = audio, Target = volume, Spatial = spatial });
        }

        private static void SetLevel(AudioSource audio, float db)
        {
            audio.spatialBlend = db > 0 ? 1 : 0;
            audio.dopplerLevel = 0;
            if (db <= 0) return;
            const float distance = 16384;
            audio.minDistance = .01f;
            audio.maxDistance = distance * SourceBsp.Units;
            var samples = new Keyframe[65];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / 64f;
                samples[i] = new Keyframe(t * t, SoundGain(db, t * t * distance));
            }
            audio.rolloffMode = AudioRolloffMode.Custom;
            audio.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(samples));
        }

        // engine/sound_shared.cpp:19-25,53-126. defaults for reference spl, foliage and compression.
        internal static float SoundGain(float db, float distance)
        {
            if (db == 0) return 1;
            float relative = distance / 36f * Mathf.Pow(10f, (60f - db + distance / 300f) / 20f);
            float gain = 1f / Mathf.Max(relative, .1f);
            if (gain > .5f)
            {
                float exponent = Mathf.Lerp(2.5f, .8f, (db - 90f) / 50f);
                gain = 1f - .5f * Mathf.Pow(.5f / gain, exponent);
            }
            if (gain >= .01f) return gain;
            gain = .01f * (2f - relative * .01f);
            return gain > 0 ? gain : .001f;
        }

        // client/c_soundscape.cpp:42,497-525,1237-1243,1290-1314. fade at one unit per three seconds.
        private void UpdateSoundscapes()
        {
            for (int i = soundLoops.Count - 1; i >= 0; i--)
            {
                var loop = soundLoops[i];
                if (loop.Source)
                {
                    loop.Source.volume = Mathf.MoveTowards(loop.Source.volume, loop.Target, Time.deltaTime / 3f);
                    if (loop.Target != 0 || loop.Source.volume != 0) continue;
                    Destroy(loop.Source.gameObject);
                }
                soundLoops.RemoveAt(i);
            }
            foreach (var layer in randomSounds)
            {
                if (Time.time < layer.Next) continue;
                var listener = SoundListener;
                if (!listener) continue;
                PlayLayer(layer, listener);
                layer.Next = Time.time + Roll(layer.Time);
            }
        }
    }
}
