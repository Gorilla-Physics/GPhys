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
using UnityEngine;

namespace GPhys.Types.SourceDsp
{
    internal static class SourceDspRoomBus
    {
        private static SamplePair[] _bus = new SamplePair[2048];
        private static readonly object Lock = new object();
        private static volatile int lastDrain;
        private static volatile bool ready;

        internal static bool Receiving => ready && unchecked((uint)(Environment.TickCount - lastDrain)) < 200u;

        internal static void Add(float[] data, int channels, int frames, float gain, bool scaleDry)
        {
            float dry = 1f - gain;
            lock (Lock)
            {
                if (_bus.Length < frames)
                    Array.Resize(ref _bus, frames);

                for (int i = 0, b = 0; i < frames; i++, b += channels)
                {
                    int left = (int)(data[b] * gain * 32767f);
                    _bus[i].Left += left;
                    _bus[i].Right += channels == 1 ? left : (int)(data[b + 1] * gain * 32767f);
                    if (!scaleDry) continue;

                    data[b] *= dry;
                    for (int c = 1; c < channels; c++)
                        data[b + c] *= dry;
                }
            }
        }

        internal static void Drain(ref SamplePair[] room, int frames)
        {
            Array.Clear(room, 0, room.Length);
            lock (Lock)
            {
                SamplePair[] filled = _bus;
                _bus = room;
                room = filled;
                lastDrain = Environment.TickCount;
                ready = true;
            }
            if (room.Length < frames)
                Array.Resize(ref room, frames);
        }

        internal static void Reset()
        {
            lock (Lock)
            {
                ready = false;
                Array.Clear(_bus, 0, _bus.Length);
            }
        }
    }

    internal class SourceDspSourceTap : MonoBehaviour
    {
        internal AudioSource Source;
        internal bool Tracked;

        private float _mixMin = -1f;
        private float _mixMax = -1f;

        private AudioClip _lastClip;
        private DspClipSettings _settings = DspClipSettings.Default;

        private volatile float _dspMix;
        private volatile bool _active;

        private volatile float _faceScale = 1f;

        private int _awayDsp = -1;

        private SamplePair[] _awayScratch;

        private void Awake()
        {
            if (Source == null)
                Source = GetComponent<AudioSource>();
        }

        private void OnEnable()
        {
            _mixMin = -1f;
            _mixMax = -1f;
            _dspMix = 0f;
            _faceScale = 1f;
        }

        private void OnDisable()
        {
            _active = false;
            ReleaseAwayDsp();
        }

        private void OnDestroy() => ReleaseAwayDsp();

        internal void Retire()
        {
            Tracked = false;
            _active = false;
            _oneShot = null;
            _lastClip = null;
            _settings = DspClipSettings.Default;
            enabled = false;
        }

        private void ReleaseAwayDsp()
        {
            if (_awayDsp < 0)
                return;

            SourceDspSystem sys = SourceDspSystem.Current;

            if (sys != null)
                sys.FreeSourceDsp(_awayDsp);

            _awayDsp = -1;
        }

        private AudioClip _oneShot;
        private double _oneShotEnd;

        internal void BeginPlayback(SourceDspSystem sys, Transform listener, AudioClip oneShot)
        {
            _oneShot = oneShot;
            if (oneShot != null)
                _oneShotEnd = AudioSettings.dspTime + oneShot.length / Mathf.Max(0.01f, Mathf.Abs(Source.pitch));
            _mixMin = _mixMax = -1f;
            Refresh(sys, listener);
        }

        internal void Tick(SourceDspSystem sys, Transform listener)
        {
            if (!Source.isPlaying || Source.mute || Source.isVirtual || Source.bypassEffects)
            {
                _active = false;
                _oneShot = null;
                ReleaseAwayDsp();
                return;
            }
            Refresh(sys, listener);
        }

        private void Refresh(SourceDspSystem sys, Transform listener)
        {
            if (_oneShot != null && AudioSettings.dspTime >= _oneShotEnd)
                _oneShot = null;
            AudioClip clip = _oneShot != null ? _oneShot : Source.clip;
            if (clip != _lastClip)
            {
                _lastClip = clip;
                _settings = SourceDspClips.Get(clip);

                _mixMin = -1f;
                _mixMax = -1f;
            }

            if (_settings.Dry)
            {
                _active = false;
                _dspMix = 0f;

                ReleaseAwayDsp();

                if (enabled)
                    enabled = false;

                return;
            }

            if (!enabled)
                enabled = true;

            if (listener == null)
            {
                _active = false;
                return;
            }

            float distIn = Vector3.Distance(listener.position, transform.position) * DspMath.UnityToSource;

            _dspMix = sys.GetDspMix(distIn, _settings.SndLvl, ref _mixMin, ref _mixMax);

            UpdateFacing(sys, listener);

            _active = _dspMix > 0f || _faceScale < 1f;
        }

        private void UpdateFacing(SourceDspSystem sys, Transform listener)
        {
            if (!_settings.Directional || _settings.Omni || !sys.DirectionalFx)
            {
                _faceScale = 1f;
                ReleaseAwayDsp();
                return;
            }

            Vector3 toListener = listener.position - transform.position;

            float dspFace = toListener.sqrMagnitude > 0.000001f
                ? Vector3.Dot(transform.forward, toListener.normalized)
                : 1f;

            float scale = (dspFace + 1f) / 2f;

            scale *= 1f / SourceDspSystem.FaceCone;

            _faceScale = Mathf.Clamp01(scale);

            if (_awayDsp < 0 && _faceScale < 1f)
            {
                if (_awayScratch == null)
                    _awayScratch = new SamplePair[2048];
                _awayDsp = sys.AllocFacingAwayDsp();
            }
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (!_active || !SourceDspSystem.Enabled || channels <= 0 || !SourceDspRoomBus.Receiving)
                return;

            float mix = Math.Min(_dspMix, 0.8f);
            float scale = _faceScale;

            int frames = data.Length / channels;

            float dry = 1f - mix;
            float away = (1f - scale) * dry;
            int slot = _awayDsp;
            SourceDspSystem sys = SourceDspSystem.Current;
            if (ReferenceEquals(sys, null) || !sys.Running) return;
            bool directional = away > 0f && slot >= 0;

            if (mix > 0f)
                SourceDspRoomBus.Add(data, channels, frames, mix, !directional);

            if (!directional)
                return;

            float facing = scale * dry;
            if (_awayScratch.Length < frames)
                _awayScratch = new SamplePair[frames];

            for (int i = 0; i < frames; i++)
            {
                int b = i * channels;

                float l = data[b];
                float r = channels > 1 ? data[b + 1] : l;

                _awayScratch[i].Left = (int)(l * away * 32767f);
                _awayScratch[i].Right = (int)(r * away * 32767f);
            }

            sys.Process(slot, _awayScratch, frames);

            const float inv = 1f / 32767f;

            for (int i = 0; i < frames; i++)
            {
                int b = i * channels;

                float l = data[b] * facing + _awayScratch[i].Left * inv;
                float r = (channels > 1 ? data[b + 1] : data[b]) * facing + _awayScratch[i].Right * inv;

                data[b] = l;

                if (channels > 1)
                    data[b + 1] = r;

                for (int c = 2; c < channels; c++)
                    data[b + c] *= facing;
            }
        }
    }

    internal sealed class SourceDspSpeaker : MonoBehaviour
    {
        private SourceDspSystem system;
        private SamplePair[] samples = new SamplePair[2048];
        private volatile int slot = -1;

        internal void Configure(int preset)
        {
            system = SourceDspSystem.Current;
            if (system) slot = system.AllocSpeakerDsp(preset);
        }

        private void OnDestroy()
        {
            int previous = slot;
            slot = -1;
            if (system && previous >= 0) system.FreeSourceDsp(previous);
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            int current = slot;
            if (current < 0 || channels < 1 || !SourceDspSystem.Enabled) return;
            int frames = data.Length / channels;
            if (samples.Length < frames) samples = new SamplePair[frames];
            for (int i = 0; i < frames; i++)
            {
                int index = i * channels;
                samples[i].Left = (int)(data[index] * 32767f);
                samples[i].Right = channels > 1 ? (int)(data[index + 1] * 32767f) : samples[i].Left;
            }
            system.Process(current, samples, frames);
            for (int i = 0; i < frames; i++)
            {
                data[i * channels] = DspMath.Clip(samples[i].Left) / 32767f;
                if (channels > 1) data[i * channels + 1] = DspMath.Clip(samples[i].Right) / 32767f;
            }
        }
    }

    internal class SourceDspListenerFilter : MonoBehaviour
    {
        internal SourceDspSystem System;

        private SamplePair[] _room = new SamplePair[2048];
        private SamplePair[] _total = new SamplePair[2048];

        private void OnAudioFilterRead(float[] data, int channels)
        {
            SourceDspSystem sys = System;

            if (!SourceDspSystem.Enabled || ReferenceEquals(sys, null) || !sys.Running || channels <= 0)
                return;

            int frames = data.Length / channels;

            if (_room.Length < frames || _total.Length < frames)
            {
                _room = new SamplePair[frames];
                _total = new SamplePair[frames];
            }

            for (int i = 0; i < frames; i++)
            {
                int b = i * channels;

                _total[i].Left = (int)(data[b] * 32767f);
                _total[i].Right = (int)((channels > 1 ? data[b + 1] : data[b]) * 32767f);
            }

            SourceDspRoomBus.Drain(ref _room, frames);

            sys.Process(sys.IdspRoom, _room, frames);
            for (int i = 0; i < frames; i++)
            {
                _total[i].Left += _room[i].Left;
                _total[i].Right += _room[i].Right;
            }

            sys.Process(sys.IdspWater, _total, frames);
            sys.Process(sys.IdspPlayer, _total, frames);

            const float inv = 1f / 32767f;

            for (int i = 0; i < frames; i++)
            {
                int b = i * channels;

                int l = DspMath.Clip(_total[i].Left);
                int r = DspMath.Clip(_total[i].Right);

                data[b] = l * inv;

                if (channels > 1)
                    data[b + 1] = r * inv;

                for (int c = 2; c < channels; c++)
                    data[b + c] = ((c & 1) == 0 ? l : r) * inv;
            }
        }
    }
}
