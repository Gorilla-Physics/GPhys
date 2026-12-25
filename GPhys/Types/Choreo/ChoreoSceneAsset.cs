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
using System.IO;
using UnityEngine;

namespace GPhys.Types.Choreo
{
    public enum EventType : byte
    {
        Unspecified, Section, Expression, LookAt, MoveTo, Speak, Gesture, Sequence, Face, FireTrigger,
        FlexAnimation, SubScene, Loop, Interrupt, StopPoint, Permit_Responses, Generic, Camera, Script
    }
    public enum CaptionType : byte { Master, Slave, Disabled }
    [Serializable]
    public struct ChoreoTag
    {
        public string name;
        public float value;
        public bool locked;
        public ChoreoTag(string name, float value, bool locked = false)
        { this.name = name; this.value = value; this.locked = locked; }
    }
    [Serializable]
    public sealed class ChoreoEvent
    {
        public EventType type;
        public string name = "", param = "", param2 = "", param3 = "", relativeTag = "", relativeWav = "", captionToken = "";
        public float start, end = -1, distance, sequenceDuration = -1;
        public float loopTarget, automationDelay;
        public bool automationCancel;
        public int pitch, yaw, loopCount = -1, defaultCurve = 0x101;
        public bool active = true, resumeCondition, lockBodyFacing, forceShortMovement, fixedLength,
            playOverScript, syncToFollowingGesture, combinedFile, genderToken, noAttenuation;
        public CaptionType caption;
        public ChoreoTag[] tags = Array.Empty<ChoreoTag>(), timing = Array.Empty<ChoreoTag>(),
            playback = Array.Empty<ChoreoTag>(), shifted = Array.Empty<ChoreoTag>();
        public FlexAnimationTrack[] tracks = Array.Empty<FlexAnimationTrack>();
        public Ramp ramp = new Ramp();
        public float Duration => Math.Max(0, end - start);
        public float Intensity(float time) => end < 0 ? 0 : ramp.Sample(time - start, Duration, false, 0, defaultCurve);

        ExpressionSample Marker(int i)
        {
            if (i < 0) return new ExpressionSample(0, 0);
            if (i >= playback.Length) return new ExpressionSample(1, 1);
            return new ExpressionSample(playback[i].value, shifted[i].value);
        }
        bool Linear(int i)
        {
            if (i < 0 || i >= playback.Length) return false;
            string tag = playback[i].name;
            return string.Equals(tag, "loop", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(tag, "end", StringComparison.OrdinalIgnoreCase);
        }
        public float OriginalTime(float fraction)
        {
            if (type != EventType.Gesture || playback.Length == 0 || playback.Length != shifted.Length) return fraction;
            if (fraction <= 0) return 0;
            int i = 0;
            while (i < playback.Length && playback[i].value < fraction) i++;
            var p = Marker(i - 2); var a = Marker(i - 1); var b = Marker(i); var n = Marker(i + 1);
            float t = Mathf.InverseLerp(a.time, b.time, fraction);
            if (Linear(i - 1) && Linear(i)) return Mathf.Lerp(a.value, b.value, t);
            if (Linear(i - 1)) p = new ExpressionSample(2 * a.time - b.time, 2 * a.value - b.value);
            if (Linear(i)) n = new ExpressionSample(2 * b.time - a.time, 2 * b.value - a.value);
            return Curves.Interpolate(Interpolator.CatmullX, p, a, b, n, t);
        }
    }

    [Serializable]
    public sealed class ChoreoChannel
    {
        public string name = "";
        public bool active = true;
        public ChoreoEvent[] events = Array.Empty<ChoreoEvent>();
    }
    [Serializable]
    public sealed class ChoreoActor
    {
        public string name = "", model = "";
        public bool active = true;
        public ChoreoChannel[] channels = Array.Empty<ChoreoChannel>();
    }

    [Serializable]
    public sealed class ChoreoScene
    {
        public string map = "";
        public int fps = 60;
        public uint crc;
        public bool snap, ignorePhonemes;
        public ChoreoTag[] scales = Array.Empty<ChoreoTag>();
        public Ramp ramp = new Ramp();
        public ChoreoActor[] actors = Array.Empty<ChoreoActor>();
        public ChoreoEvent[] events = Array.Empty<ChoreoEvent>();

        public void ResolveTags()
        {
            var speech = new List<ChoreoEvent>();
            foreach (var actor in actors)
                foreach (var ch in actor.channels)
                    foreach (var e in ch.events) if (e.type == EventType.Speak) speech.Add(e);
            foreach (var actor in actors)
                foreach (var ch in actor.channels)
                    foreach (var e in ch.events)
                        if (!string.IsNullOrEmpty(e.relativeTag)) Resolve(e, speech);
        }

        static void Resolve(ChoreoEvent e, List<ChoreoEvent> speech)
        {
            foreach (var line in speech)
            {
                if (!line.param.Contains(e.relativeWav)) continue;
                foreach (var tag in line.tags)
                {
                    if (!string.Equals(tag.name, e.relativeTag, StringComparison.OrdinalIgnoreCase)) continue;
                    float start = line.start + line.Duration * tag.value;
                    if (e.end >= 0) e.end = start + e.Duration;
                    e.start = start;
                    return;
                }
            }
        }
    }

    public sealed class ChoreoSceneAsset : ScriptableObject
    {
        public ChoreoScene scene = new ChoreoScene();
        public byte[] ToBytes()
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(0x01444347);
            new SceneCodec(writer, null).Transfer(scene);
            return stream.ToArray();
        }
        public static ChoreoSceneAsset FromBytes(byte[] bytes)
        {
            using var reader = new BinaryReader(new MemoryStream(bytes, false));
            if (reader.ReadInt32() != 0x01444347) throw new InvalidDataException("bad scene version");
            var data = new ChoreoScene();
            new SceneCodec(null, reader).Transfer(data);
            if (reader.BaseStream.Position != bytes.Length) throw new InvalidDataException("trailing scene bytes");
            var asset = CreateInstance<ChoreoSceneAsset>();
            asset.scene = data;
            return asset;
        }
    }

    internal sealed class SceneCodec
    {
        readonly BinaryWriter w;
        readonly BinaryReader r;
        internal SceneCodec(BinaryWriter writer, BinaryReader reader) { w = writer; r = reader; }
        void Field(ref string x) { if (r == null) w.Write(x ?? ""); else x = r.ReadString(); }
        void Field(ref float x) { if (r == null) w.Write(x); else x = r.ReadSingle(); }
        void Field(ref int x) { if (r == null) w.Write(x); else x = r.ReadInt32(); }
        void Field(ref bool x) { if (r == null) w.Write(x); else x = r.ReadBoolean(); }
        void ArraySize<T>(ref T[] a)
        {
            if (r == null) { w.Write(a.Length); return; }
            int n = r.ReadInt32();
            if (n < 0 || n > 1000000 || n > r.BaseStream.Length - r.BaseStream.Position) throw new InvalidDataException("bad scene array");
            a = new T[n];
        }
        void Items<T>(ref T[] a, Action<T> transfer) where T : class, new()
        {
            ArraySize(ref a);
            for (int i = 0; i < a.Length; i++)
            {
                if (r != null) a[i] = new T();
                transfer(a[i]);
            }
        }
        void Tags(ref ChoreoTag[] a)
        {
            ArraySize(ref a);
            for (int i = 0; i < a.Length; i++)
            {
                Field(ref a[i].name); Field(ref a[i].value); Field(ref a[i].locked);
            }
        }
        void EdgeData(ref Edge e) { Field(ref e.active); Field(ref e.zero); Field(ref e.curve); }
        void Curve(Ramp c)
        {
            EdgeData(ref c.left); EdgeData(ref c.right);
            ArraySize(ref c.samples);
            for (int i = 0; i < c.samples.Length; i++)
            {
                ref var p = ref c.samples[i];
                Field(ref p.time); Field(ref p.value); Field(ref p.curve);
            }
        }
        void Track(FlexAnimationTrack t)
        {
            Field(ref t.name); Field(ref t.active); Field(ref t.combo);
            Field(ref t.min); Field(ref t.max); Curve(t.magnitude); Curve(t.balance);
        }
        void Event(ChoreoEvent e)
        {
            if (r == null) { w.Write((byte)e.type); w.Write((byte)e.caption); }
            else { e.type = (EventType)r.ReadByte(); e.caption = (CaptionType)r.ReadByte(); }
            Field(ref e.name); Field(ref e.param); Field(ref e.param2); Field(ref e.param3);
            Field(ref e.relativeTag); Field(ref e.relativeWav); Field(ref e.captionToken);
            Field(ref e.start); Field(ref e.end); Field(ref e.distance); Field(ref e.sequenceDuration);
            if (e.type == EventType.Loop) Field(ref e.loopTarget);
            if (e.type == EventType.Section) { Field(ref e.automationDelay); Field(ref e.automationCancel); }
            Field(ref e.pitch); Field(ref e.yaw); Field(ref e.loopCount); Field(ref e.defaultCurve);
            Field(ref e.active); Field(ref e.resumeCondition); Field(ref e.lockBodyFacing);
            Field(ref e.forceShortMovement); Field(ref e.fixedLength); Field(ref e.playOverScript);
            Field(ref e.syncToFollowingGesture); Field(ref e.combinedFile); Field(ref e.genderToken);
            Field(ref e.noAttenuation); Tags(ref e.tags); Tags(ref e.timing); Tags(ref e.playback);
            Tags(ref e.shifted); Items(ref e.tracks, Track); Curve(e.ramp);
        }
        void Channel(ChoreoChannel c) { Field(ref c.name); Field(ref c.active); Items(ref c.events, Event); }
        void Actor(ChoreoActor a) { Field(ref a.name); Field(ref a.model); Field(ref a.active); Items(ref a.channels, Channel); }
        internal void Transfer(ChoreoScene s)
        {
            Field(ref s.map); Field(ref s.fps); Field(ref s.snap); Field(ref s.ignorePhonemes);
            if (r == null) w.Write(s.crc); else s.crc = r.ReadUInt32();
            Tags(ref s.scales); Curve(s.ramp); Items(ref s.events, Event); Items(ref s.actors, Actor);
        }
    }

    internal sealed class SceneFlexLayer
    {
        readonly ChoreoEvent e;
        readonly ControllerValue[] expression;
        readonly int[] ids;

        public SceneFlexLayer(ChoreoEvent e, ISceneLibrary library)
        {
            this.e = e;
            if (e.type == EventType.Expression)
            {
                expression = library?.Expression(e.param, e.param2);
                if (expression == null) ChoreoLog.Warning("missing expression " + e.param2);
                else
                {
                    ids = new int[expression.Length];
                    for (int i = 0; i < ids.Length; i++) ids[i] = FlexRules.Controller(expression[i].name);
                }
            }
            if (e.type == EventType.FlexAnimation)
            {
                ids = new int[2 * e.tracks.Length];
                for (int i = 0; i < e.tracks.Length; i++)
                {
                    var t = e.tracks[i];
                    ids[2 * i] = FlexRules.Controller(t.combo ? "right_" + t.name : t.name);
                    ids[2 * i + 1] = t.combo ? FlexRules.Controller("left_" + t.name) : -1;
                }
            }
        }

        public void Mix(float[] values, float t, float weight)
        {
            if (expression != null)
            {
                for (int i = 0; i < expression.Length; i++)
                {
                    int j = ids[i];
                    if (j < 0) continue;
                    var v = expression[i];
                    values[j] = Mathf.Lerp(values[j], v.value, v.influence * weight);
                }
            }
            else if (e.type == EventType.FlexAnimation)
            {
                for (int i = 0; i < e.tracks.Length; i++)
                {
                    var track = e.tracks[i];
                    if (!track.active) continue;
                    for (int side = 0; side < (track.combo ? 2 : 1); side++)
                    {
                        int j = ids[i * 2 + side];
                        if (j >= 0) values[j] = Mathf.Lerp(values[j], track.Sample(t, e.Duration, side), weight);
                    }
                }
            }
        }
    }
}
