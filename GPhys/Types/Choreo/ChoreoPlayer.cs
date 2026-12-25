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

namespace GPhys.Types.Choreo
{
    public sealed class ChoreoPlayer : MonoBehaviour
    {
        public ChoreoSceneAsset asset;
        public SceneBindingsHost bindings;
        public bool playOnStart, pauseAtStopPoint = true;
        [Min(0)] public float timeScale = 1, soundLatency;
        public ISceneSoundResolver Sounds { get; set; }
        public IChoreoActorResolver Actors { get; set; }
        public ISceneLibrary Library { get; set; }
        public event Action<ActorBinding, ChoreoEvent> Started, Ended, FireTrigger, Generic;
        public event Action<ActorBinding, Vector3, float, ChoreoEvent> MoveTo;
        public event Action<ActorBinding, bool> PermitResponses;
        public event Action Completed, StopPoint;
        public Func<ActorBinding, ChoreoEvent, bool> ResumeCondition { get; set; }
        public bool Playing => clock != null && clock.running;
        public bool Paused => clock != null && clock.paused;
        public bool Interruptible => interrupts > 0;
        public float SceneTime => clock?.time ?? 0;
        public float Duration => clock?.duration ?? 0;
        int interrupts;
        bool cancelPending;
        Clock clock;
        FlexLipSync[] lips = Array.Empty<FlexLipSync>();

        void Start() { if (playOnStart) Play(); }
        void Update() => Advance(Time.deltaTime);
        void OnDisable() => Stop();
        public void Play() => Play(asset);
        public void Play(ChoreoSceneAsset value)
        {
            Stop();
            if (!value) { ChoreoLog.Error("missing scene"); return; }
            asset = value;
            Actors ??= bindings; Sounds ??= bindings; Library ??= bindings;
            var used = new List<FlexLipSync>();
            clock = new Clock(this, value.scene, null, used, false);
            lips = used.ToArray();
            clock.Reset();
            Advance(0);
        }
        public void Stop()
        {
            clock?.Stop();
            foreach (var lip in lips) if (lip) lip.ClearScene();
            cancelPending = false; interrupts = 0;
        }
        public void Pause() => clock?.Pause(true);
        public void Resume() => clock?.Pause(false);
        public void Interrupt()
        {
            if (Interruptible) Stop();
            else if (Playing) cancelPending = true;
        }
        public void Seek(float seconds)
        {
            if (clock == null) return;
            Stop(); clock.Reset();
            clock.Jump(Mathf.Clamp(seconds, 0, Duration));
            Advance(0);
        }
        public void Advance(float seconds)
        {
            if (!Playing) return;
            float dt = Math.Max(0, seconds) * Math.Max(0, timeScale);
            var current = clock;
            current.Tick(dt);
            if (current != clock) return;
            foreach (var lip in lips) if (lip) lip.ClearScene();
            if (current.running) current.SampleFlex();
            else if (current.finished) Completed?.Invoke();
        }

        struct Cue
        {
            public ChoreoEvent e;
            public ActorBinding actor, target;
            public float start, end;
            public int order, remaining, voice;
            public bool active;
            public AudioClip sound;
            public SentenceData sentence;
            public SceneFlexLayer layer;
            public Clock child;
        }

        sealed class Clock
        {
            readonly ChoreoPlayer host;
            readonly ChoreoScene scene;
            readonly Cue[] cues;
            int next, firstLive;
            float automation;
            bool cancel, section;
            int conditionsFrom;
            public bool running, paused, finished;
            public float time, duration;

            public Clock(ChoreoPlayer host, ChoreoScene scene, ActorBinding parent, List<FlexLipSync> used, bool nested)
            {
                this.host = host; this.scene = scene;
                var list = new List<Cue>();
                void Add(ChoreoEvent e, ActorBinding actor)
                {
                    if (!e.active || string.Equals(e.name, "NULL", StringComparison.OrdinalIgnoreCase) ||
                        (nested && e.type == EventType.SubScene)) return;
                    var c = new Cue { e = e, actor = actor, start = e.start, end = Math.Max(e.start, e.end), order = list.Count };
                    if (e.type == EventType.MoveTo && e.end < 0) c.end = e.start + 1;
                    if (e.type == EventType.LookAt || e.type == EventType.Face || e.type == EventType.MoveTo)
                    {
                        c.target = host.Actors?.Resolve(e.param, actor);
                        if (c.target == null) ChoreoLog.Warning("missing target " + e.param);
                    }
                    if (e.type == EventType.Speak)
                    {
                        if (host.Sounds == null || !host.Sounds.Resolve(e.param, out c.sound, out c.sentence))
                            ChoreoLog.Warning("missing sound " + e.param);
                        if (scene.ignorePhonemes) c.sentence = null;
                        if (c.sound && c.end <= e.start) c.end = e.start + c.sound.length;
                    }
                    if (e.type == EventType.SubScene)
                    {
                        var sub = host.Library?.SubScene(e.param);
                        if (sub)
                        {
                            c.child = new Clock(host, sub.scene, actor, used, true);
                            if (c.end <= c.start) c.end = c.start + c.child.duration;
                        }
                        else ChoreoLog.Warning("missing subscene " + e.param);
                    }
                    if (e.type == EventType.Expression || e.type == EventType.FlexAnimation)
                        c.layer = new SceneFlexLayer(e, host.Library);
                    duration = Math.Max(duration, e.type == EventType.Speak ? c.end - Math.Max(0, host.soundLatency) : c.end);
                    list.Add(c);
                }
                foreach (var e in scene.events) Add(e, null);
                foreach (var a in scene.actors)
                {
                    if (!a.active) continue;
                    var actor = host.Actors?.Resolve(a.name, parent);
                    if (actor == null) { ChoreoLog.Warning("missing actor " + a.name); continue; }
                    actor.Bind();
                    if (actor.lip && !used.Contains(actor.lip)) used.Add(actor.lip);
                    foreach (var ch in a.channels)
                        if (ch.active) foreach (var e in ch.events) Add(e, actor);
                }
                cues = list.ToArray();
                for (int i = 0; i < cues.Length; i++)
                {
                    ref var c = ref cues[i];
                    if (c.e.type != EventType.Speak && c.e.type != EventType.StopPoint) continue;
                    float shift = Math.Max(0, host.soundLatency);
                    c.start -= shift; c.end -= shift;
                    if (c.e.type == EventType.Speak)
                        foreach (var gate in cues)
                            if (gate.e.type == EventType.Section && gate.start >= c.start && gate.start <= c.e.start)
                                c.start = gate.start;
                }
                Array.Sort(cues, (a, b) =>
                {
                    int byTime = a.start.CompareTo(b.start);
                    if (byTime != 0) return byTime;
                    if (a.e.end >= 0 && b.e.end >= 0 && a.end != b.end) return b.end.CompareTo(a.end);
                    if (a.actor != b.actor || a.actor == null)
                    {
                        int byName = string.CompareOrdinal(a.e.name, b.e.name);
                        if (byName != 0) return byName;
                    }
                    return a.order.CompareTo(b.order);
                });
            }

            public void Reset()
            {
                conditionsFrom = firstLive = next = 0; section = false; time = automation = 0; running = true; paused = finished = false;
                for (int i = 0; i < cues.Length; i++) cues[i].remaining = cues[i].e.loopCount;
            }
            public void Pause(bool state)
            {
                if (!running) return;
                paused = state;
                if (!state) { automation = 0; if (section) conditionsFrom = next; section = false; }
                for (int i = 0; i < next; i++)
                {
                    ref var c = ref cues[i];
                    if (!c.active) continue;
                    if (c.e.type == EventType.Speak && c.actor?.lip && c.voice == c.actor.lip.PlaybackId) c.actor.lip.Pause(state);
                    c.child?.Pause(state);
                }
            }
            public void Stop()
            {
                running = false; paused = false;
                for (int i = 0; i < next; i++) End(ref cues[i]);
            }
            int LowerBound(float at)
            {
                int l = 0, r = cues.Length;
                while (l < r) { int m = (l + r) / 2; if (cues[m].start < at) l = m + 1; else r = m; }
                return l;
            }
            public void Jump(float at)
            {
                for (int i = 0; i < next; i++) End(ref cues[i]);
                time = at; firstLive = 0; next = LowerBound(time); conditionsFrom = next;
                for (int i = 0; i < next; i++)
                    if (cues[i].end > time && cues[i].e.type != EventType.Loop) Begin(ref cues[i]);
            }
            public void Tick(float dt)
            {
                if (!running) return;
                if (paused)
                {
                    if (!section) return;
                    if (automation > 0)
                    {
                        automation -= dt;
                        if (automation > 0) return;
                        dt = -automation;
                    }
                    else if (host.ResumeCondition != null)
                    {
                        for (int i = conditionsFrom; i < next; i++)
                            if (cues[i].e.resumeCondition && !host.ResumeCondition(cues[i].actor, cues[i].e)) return;
                    }
                    if (cancel) { Stop(); return; }
                    Pause(false);
                }
                float goal = time + dt;
                int jumps = 0;
                while (next < cues.Length && cues[next].start <= goal)
                {
                    ref var c = ref cues[next];
                    float boundary = Math.Max(time, c.start);
                    Process(boundary);
                    if (!running || paused) return;
                    next++;
                    Begin(ref c);
                    if (!running) return;
                    if (c.end <= time) End(ref c);
                    if (paused) return;
                    if (c.e.type == EventType.Loop && c.remaining != 0 && c.e.loopTarget >= 0 && c.e.loopTarget < time)
                    {
                        if (++jumps > 4096) { ChoreoLog.Error("scene loop limit exceeded"); Stop(); return; }
                        if (c.remaining > 0) c.remaining--;
                        goal -= time - c.e.loopTarget;
                        Jump(c.e.loopTarget);
                    }
                }
                Process(Math.Min(goal, duration));
                if (running && !paused && time >= duration && next == cues.Length) { finished = true; Stop(); }
            }
            void Begin(ref Cue c)
            {
                var e = c.e; var a = c.actor;
                c.active = true;
                host.Started?.Invoke(a, e);
                if (!running) return;
                switch (e.type)
                {
                    case EventType.Speak:
                        if (c.sound && a?.lip)
                        {
                            a.lip.Play(c.sound, c.sentence, Math.Max(0, time - e.start + host.soundLatency), host.timeScale);
                            c.voice = a.lip.PlaybackId;
                        }
                        break;
                    case EventType.Gesture:
                    case EventType.Sequence: a?.animation?.Begin(e); break;
                    case EventType.SubScene:
                        if (c.child != null) { c.child.Reset(); c.child.Tick(Math.Max(0, time - c.start)); }
                        break;
                    case EventType.Section: section = true; automation = e.automationDelay; cancel = e.automationCancel; Pause(true); break;
                    case EventType.StopPoint:
                        if (host.pauseAtStopPoint) Pause(true);
                        host.StopPoint?.Invoke();
                        break;
                    case EventType.Interrupt:
                        host.interrupts++;
                        if (host.cancelPending) host.Stop();
                        break;
                    case EventType.Permit_Responses: host.PermitResponses?.Invoke(a, true); break;
                    case EventType.FireTrigger: host.FireTrigger?.Invoke(a, e); break;
                    case EventType.Generic: host.Generic?.Invoke(a, e); break;
                    case EventType.MoveTo:
                        if (c.target != null) host.MoveTo?.Invoke(a, c.target.Position, e.distance * SourceSpace.Scale, e);
                        break;
                }
            }
            void End(ref Cue c)
            {
                if (!c.active) return;
                c.active = false;
                switch (c.e.type)
                {
                    case EventType.Interrupt: host.interrupts--; break;
                    case EventType.Permit_Responses: host.PermitResponses?.Invoke(c.actor, false); break;
                    case EventType.Gesture:
                    case EventType.Sequence: c.actor?.animation?.End(c.e); break;
                    case EventType.Speak:
                        if (c.actor?.lip && c.voice == c.actor.lip.PlaybackId) c.actor.lip.Stop();
                        break;
                    case EventType.SubScene: c.child?.Stop(); break;
                    case EventType.LookAt:
                    case EventType.Face:
                        if (c.target != null) c.actor?.bones?.Aim(c.target.Position, c.e.type == EventType.Face, 0, c.e);
                        break;
                }
                host.Ended?.Invoke(c.actor, c.e);
            }

            void Process(float at)
            {
                float previous = time; time = at;
                float gain = scene.ramp.Sample(time, duration);
                for (int i = firstLive; i < next && running; i++)
                {
                    ref var c = ref cues[i];
                    if (!c.active) continue;
                    var e = c.e; var a = c.actor;
                    float sample = Math.Min(c.end, time), local = sample - e.start;
                    float weight = gain * e.Intensity(sample);
                    if (c.child != null) c.child.Tick(Math.Max(0, sample - previous));
                    if (a != null)
                    {
                        switch (e.type)
                        {
                            case EventType.Gesture:
                            case EventType.Sequence:
                                float cycle = e.Duration > 0 ? Mathf.Clamp01(local / e.Duration) : 0;
                                a.animation?.Sample(e, e.OriginalTime(cycle), weight);
                                break;
                            case EventType.LookAt:
                            case EventType.Face:
                                if (c.target != null) a.bones?.Aim(c.target.Position, e.type == EventType.Face, weight, e);
                                break;
                            case EventType.Speak:
                                if (a.lip && a.lip.PlaybackId == c.voice && a.lip.audioSource) a.lip.audioSource.pitch = host.timeScale;
                                break;

                        }
                    }
                    if (time >= c.end) End(ref c);
                }
                while (firstLive < next && !cues[firstLive].active) firstLive++;
            }

            public void SampleFlex()
            {
                float gain = scene.ramp.Sample(time, duration);
                for (int i = firstLive; i < next; i++)
                {
                    ref var c = ref cues[i];
                    if (!c.active) continue;
                    if (c.child != null && c.child.running) c.child.SampleFlex();
                    if (c.e.type != EventType.Expression && c.e.type != EventType.FlexAnimation) continue;
                    if (c.actor?.lip) c.layer.Mix(c.actor.lip.SceneWeights, time - c.e.start, gain * c.e.Intensity(time));
                }
            }
        }
    }
}
