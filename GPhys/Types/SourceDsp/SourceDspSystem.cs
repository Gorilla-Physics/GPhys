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
using System.Collections;
using System.Collections.Generic;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.Types.SourceDsp
{
    internal class SourceDspSystem : Singleton<SourceDspSystem>
    {
        internal static SourceDspSystem Current { get; private set; }

        internal DspEngine Engine { get; private set; }
        private readonly object _engineGate = new object();

        internal void Process(int slot, SamplePair[] samples, int frames)
        {
            if (!System.Threading.Monitor.TryEnter(_engineGate)) return;
            try
            {
                if (Running) Engine.DspProcess(slot, samples, frames);
            }
            finally
            {
                System.Threading.Monitor.Exit(_engineGate);
            }
        }

        internal int IdspRoom { get; private set; } = -1;
        internal int IdspWater { get; private set; } = -1;
        internal int IdspPlayer { get; private set; } = -1;

        internal bool Running { get; private set; }

        internal Transform ListenerTransform { get; private set; }

        internal static float DspDistMin = 0.0f;
        internal static float DspDistMax = 1440.0f;

        internal static float DspVolume = 1.0f;

        internal static bool? ForceUnderwater;

        internal bool Underwater { get; private set; }

        internal static int WaterPreset = 14;

        internal static int FacingAwayPreset = 30;

        internal bool DirectionalFx => FacingAwayPreset != 0 && Engine != null && !Engine.DspOff;

        internal const float FaceCone = 0.6f;

        private SourceDspProbes _probes;
        private int _lastConstructedPreset = -1;
        private DspRoomProbe _lastProbe;

        private int _inode;

        private AudioListener _listener;
        private SourceDspListenerFilter _filter;

        private readonly List<SourceDspSourceTap> _taps = new List<SourceDspSourceTap>(64);
        private ASOPM _playback;
        private readonly List<AudioSource> _siblings = new List<AudioSource>(4);

        internal static volatile bool Enabled = true;

        internal static int ScanBudgetPerFrame = 48;

        internal static int TapUpdatesPerFrame = 24;

        internal static int MaxTaps = 96;

        internal static float ListenerSearchInterval = 0.5f;

        internal static float WaterCheckInterval = 0.1f;

        internal int TapCount => _taps.Count;
        internal float LastScanMs { get; private set; }

        // spawned prefabs that play on awake never call Play, so nothing tells us about them.
        internal static float SourceScanInterval = 3f;

        private float _nextSourceScan;
        private float _nextListenerSearch;
        private float _nextWaterCheck;
        private bool _warnedNoListener;

        private AudioSource[] _scanQueue;
        private int _scanIndex;
        private int _tapCursor;

        protected override void Awake()
        {
            base.Awake();
            if (Instance == this) Current = this;
        }

        internal void Startup()
        {
            if (Running)
                return;

            SourceDspProbeBindings.Install();

            DspMath.SoundDmaSpeed = AudioSettings.outputSampleRate > 0
                ? AudioSettings.outputSampleRate
                : DspMath.ReferenceDmaSpeed;

            Engine = new DspEngine();

            if (!Engine.InitAll(true))
            {
                Log.Error("[SourceDsp] dsp_presets.txt failed to load, the dsp system is off");
                return;
            }

            IdspRoom = Engine.DspAlloc(0, 100.0f, 1);
            IdspWater = Engine.DspAlloc(0, 100.0f, 1);
            IdspPlayer = Engine.DspAlloc(0, 100.0f, 1);

            Engine.IdspRoom = IdspRoom;

            AttachListener();

            Running = IdspRoom >= 0;

            SourceDspConsole.Register(GConsole.Instance);

            Log.Info("[SourceDsp] engine up at " + DspMath.SoundDmaSpeed + " hz, room dsp " + IdspRoom);
        }

        internal int AllocSpeakerDsp(int preset)
        {
            if (!Running || preset <= 0 || preset >= Engine.CPsetTemplates) return -1;
            lock (_engineGate) return Engine.DspAlloc(preset, 0, 1);
        }

        internal int AllocFacingAwayDsp()
        {
            if (!Running || !DirectionalFx)
                return -1;

            int idsp;
            lock (_engineGate)
                idsp = Engine.DspAlloc(FacingAwayPreset, 0.0f, 1);

            if (idsp < 0 && !_warnedFacingAwayPool)
            {
                _warnedFacingAwayPool = true;
                Log.Warn("[SourceDsp] out of dsp slots for facing-away sounds; the rest play unfiltered");
            }

            return idsp;
        }

        internal void FreeSourceDsp(int idsp)
        {
            if (Running && idsp >= 0)
                lock (_engineGate) Engine.DspFree(idsp);
        }

        private bool _warnedFacingAwayPool;

        private void OnDestroy()
        {
            if (Current != this) return;
            Shutdown();
            Current = null;
        }

        internal void Shutdown()
        {
            Running = false;
            if (_playback != null)
            {
                _playback.OnAudioSourcePlay -= OnPlay;
                _playback.OnAudioSourcePlayOneShot -= OnOneShot;
                _playback = null;
            }

            if (_filter != null)
            {
                Destroy(_filter);
                _filter = null;
            }

            for (int i = 0; i < _taps.Count; i++)
            {
                if (_taps[i] != null)
                    Destroy(_taps[i]);
            }

            _taps.Clear();

            SourceDspRoomBus.Reset();

            if (Engine != null)
            {
                lock (_engineGate)
                {
                    Engine.FreeAll();
                    Engine = null;
                }
            }

            IdspRoom = IdspWater = IdspPlayer = -1;
        }

        private void AttachListener()
        {
            SourceDspRoomBus.Reset();
            if (_filter != null) _filter.enabled = false;
            _filter = null;
            ListenerTransform = null;
            _listener = null;
            foreach (var candidate in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            {
                if (!candidate.isActiveAndEnabled) continue;
                _listener = candidate;
                break;
            }

            if (_listener == null)
            {
                if (!_warnedNoListener)
                {
                    _warnedNoListener = true;
                    Log.Warn("[SourceDsp] no AudioListener yet, waiting for one");
                }

                return;
            }

            _warnedNoListener = false;

            ListenerTransform = _listener.transform;

            _filter = _listener.gameObject.GetComponent<SourceDspListenerFilter>();

            if (_filter == null)
                _filter = _listener.gameObject.AddComponent<SourceDspListenerFilter>();

            _filter.System = this;
            _filter.enabled = true;
        }

        internal float GetDspMix(float distInches, float sndlvl, ref float mixMin, ref float mixMax)
        {
            if (mixMin < 0f && mixMax < 0f)
            {
                mixMin = Engine.DspMixMin;
                mixMax = Engine.DspMixMax;

                if ((int)sndlvl <= (int)Engine.DspDbMin)
                {
                    mixMin *= Engine.DspDbMixdrop;
                    mixMax *= Engine.DspDbMixdrop;
                }
            }

            if (Engine.DspOff)
                return 0.0f;

            float dist = Mathf.Clamp(distInches, DspDistMin, DspDistMax) - DspDistMin;

            float span = DspDistMax - DspDistMin;

            dist = span > 0f ? dist / span : 0f;

            float mix = ((mixMax - mixMin) * dist) + mixMin;

            float volume = _mapVolume ?? DspVolume;
            if (volume < 1.0f)
                mix *= volume;

            return Mathf.Clamp01(mix);
        }

        private void Update()
        {
            if (!Running || !Enabled)
                return;

            float now = Time.unscaledTime;

            if ((_listener == null || !_listener.isActiveAndEnabled || _filter == null || !_filter.isActiveAndEnabled) && now >= _nextListenerSearch)
            {
                _nextListenerSearch = now + ListenerSearchInterval;
                AttachListener();
                if (_listener != null) StartScan();
            }

            UpdateRoomPreset();

            if (now >= _nextWaterCheck)
            {
                _nextWaterCheck = now + WaterCheckInterval;
                UpdateWaterPreset();
            }

            if (_scanQueue == null && _listener != null && now >= _nextSourceScan)
                StartScan();

            if (_scanQueue != null)
                DrainScanQueue();

            UpdateTaps();
        }

        private void UpdateTaps()
        {
            if (_taps.Count == 0 || ListenerTransform == null)
                return;

            int budget = Mathf.Min(Mathf.Max(1, TapUpdatesPerFrame), _taps.Count);

            for (int n = 0; n < budget; n++)
            {
                if (_tapCursor >= _taps.Count)
                    _tapCursor = 0;

                SourceDspSourceTap tap = _taps[_tapCursor];

                if (tap == null || tap.Source == null || !tap.Source.isPlaying)
                {
                    RetireTap(tap);
                    _taps.RemoveAt(_tapCursor);
                    continue;
                }

                tap.Tick(this, ListenerTransform);

                _tapCursor++;
            }
        }

        private object _mapOwner;
        private int _mapRoom = 1, _mapPlayer;
        private float? _mapVolume;

        internal void MapPreset(object owner, int? room, int? player, float? volume)
        {
            if (!volume.HasValue && !ReferenceEquals(owner, _mapOwner)) return;
            int previous = _mapRoom;
            _mapOwner = volume.HasValue ? owner : null;
            _mapRoom = volume.HasValue ? room ?? _mapRoom : 1;
            _mapPlayer = volume.HasValue ? player ?? _mapPlayer : 0;
            _mapVolume = volume;
            if (!Running) return;
            if (previous != _mapRoom && _mapRoom == 1)
            {
                _lastProbe = null;
                _lastConstructedPreset = -1;
            }
            lock (_engineGate)
            {
                if (_mapRoom != 1 || previous != 1) Engine.DspSetPreset(IdspRoom, _mapRoom);
                Engine.DspSetPreset(IdspPlayer, _mapPlayer);
            }
        }

        private void UpdateRoomPreset()
        {
            if (_mapRoom != 1) return;
            if (ListenerTransform == null || _probes == null) return;
            DspRoomProbe probe = _probes.Poll(ListenerTransform.position, Time.unscaledTime);
            if (probe == null || probe == _lastProbe)
                return;

            _lastProbe = probe;

            _inode = (_inode + 1) % DspAutoRoomLimits.CAutoPresets;

            int ipset = Engine.DspConstructPreset(probe.SkyAbove, probe.Width, probe.Length, probe.Height,
                                                  probe.Diffusion, probe.Reflectivity, probe.SurfaceRefl, _inode);

            if (ipset <= 0 || ipset == _lastConstructedPreset)
                return;

            _lastConstructedPreset = ipset;

            lock (_engineGate) Engine.DspSetPreset(IdspRoom, ipset);
        }

        private void UpdateWaterPreset()
        {
            if (IdspWater < 0)
                return;

            Underwater = ForceUnderwater ?? ListenerIsUnderwater();

            int want = Underwater ? WaterPreset : 0;

            if (Engine.DspGetPreset(IdspWater) != want)
                lock (_engineGate) Engine.DspSetPreset(IdspWater, want);
        }

        private bool ListenerIsUnderwater()
        {
            if (ListenerTransform == null)
                return false;

            Plugin plugin = Plugin.Instance;

            if (plugin == null || plugin.allWaterVolumes == null)
                return false;

            Vector3 ears = ListenerTransform.position;

            List<GPhysWaterVolume> volumes = plugin.allWaterVolumes;

            for (int i = 0; i < volumes.Count; i++)
            {
                GPhysWaterVolume volume = volumes[i];

                if (volume == null || volume.water == null)
                    continue;

                try
                {
                    if (!volume.IsPointInsideXZ(ears))
                        continue;

                    if (ears.y < volume.GetSurfaceY())
                        return true;
                }
                catch (Exception e)
                {
                    Log.Exception(e, "[SourceDsp] testing a water volume");
                }
            }

            return false;
        }

        private static void RetireTap(SourceDspSourceTap tap)
        {
            if (tap == null) return;
            tap.Retire();
            if (tap.Source == null) Destroy(tap);
        }

        private void PruneTaps()
        {
            for (int i = _taps.Count - 1; i >= 0; i--)
            {
                var tap = _taps[i];
                if (tap != null && tap.Source != null && tap.Source.isPlaying) continue;
                RetireTap(tap);
                _taps.RemoveAt(i);
            }
        }

        private void OnPlay(AudioSource source) => TrackPlayback(source, null);

        private bool OnOneShot(AudioSource source, AudioClip clip, float volume)
        {
            TrackPlayback(source, clip);
            return false;
        }

        private void TrackPlayback(AudioSource source, AudioClip oneShot)
        {
            if (!Running || !Enabled || ListenerTransform == null || source == null || !source.isActiveAndEnabled ||
                source.mute || source.bypassEffects || MaxTaps <= 0)
                return;

            source.TryGetComponent(out SourceDspSourceTap tap);
            if (tap == null || !tap.Tracked)
            {
                if (_taps.Count >= MaxTaps)
                {
                    PruneTaps();
                    if (_taps.Count >= MaxTaps) return;
                }

                if (source.TryGetComponent<Photon.Voice.Unity.Speaker>(out _) ||
                    source.TryGetComponent<AudioListener>(out _)) return;
                source.GetComponents(_siblings);
                bool shared = _siblings.Count != 1;
                _siblings.Clear();
                if (shared) return;

                if (tap == null) tap = source.gameObject.AddComponent<SourceDspSourceTap>();
                tap.Source = source;
                tap.Tracked = true;
                _taps.Add(tap);
            }

            if (tap.Source == source)
                tap.BeginPlayback(this, ListenerTransform, oneShot);
        }

        private void StartScan()
        {
            float started = Time.realtimeSinceStartup;
            _scanQueue = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            _scanIndex = 0;
            _nextSourceScan = Time.unscaledTime + SourceScanInterval;
            LastScanMs = (Time.realtimeSinceStartup - started) * 1000f;
        }

        private void DrainScanQueue()
        {
            int budget = Mathf.Max(1, ScanBudgetPerFrame);
            int startCount = _taps.Count;
            while (budget-- > 0 && _scanIndex < _scanQueue.Length && _taps.Count < MaxTaps)
            {
                AudioSource src = _scanQueue[_scanIndex++];
                if (src == null || !src.isPlaying || src.isVirtual ||
                    (src.TryGetComponent<SourceDspSourceTap>(out var tap) && tap.Tracked))
                    continue;

                OnPlay(src);
                if (_taps.Count - startCount >= 4) break;
            }

            if (_scanIndex >= _scanQueue.Length || _taps.Count >= MaxTaps)
                _scanQueue = null;
        }

        internal void ResetRoom()
        {
            if (!Running) return;
            _lastProbe = null;
            _lastConstructedPreset = -1;
            if (_probes != null) _probes.Rebuild();
            lock (_engineGate)
            {
                Engine.ResetRoomPreset();
                if (_mapRoom != 1) Engine.DspSetPreset(IdspRoom, _mapRoom);
                Engine.DspSetPreset(IdspPlayer, _mapPlayer);
            }
            _scanQueue = null;
            _tapCursor = 0;
            PruneTaps();
            SourceDspRoomBus.Reset();
        }

        internal void OnWorldReady()
        {
            if (!Running)
                Startup();

            if (!Running)
                return;

            if (!SourceDspClips.Built || SourceDspClips.Count == 0)
                SourceDspClips.Build();

            _probes = SourceDspProbes.Instance;
            ResetRoom();
            if (_playback == null)
            {
                _playback = ASOPM.Instance;
                if (_playback != null)
                {
                    _playback.OnAudioSourcePlay += OnPlay;
                    _playback.OnAudioSourcePlayOneShot += OnOneShot;
                }
            }
            if (_listener != null) StartScan();
        }
    }

    internal static class DspAutoRoomLimits
    {
        internal const int CAutoPresets = 40;
    }
}
