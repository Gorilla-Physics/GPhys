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
using GPhys.Types.Choreo;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceScene
    {
        internal enum EventType : byte
        {
            Unspecified, Section, Expression, LookAt, MoveTo, Speak, Gesture, Sequence, Face, FireTrigger,
            FlexAnimation, Subscene, Loop, Interrupt, StopPoint, PermitResponses, Generic
        }

        internal readonly struct Event
        {
            internal readonly EventType Type;
            internal readonly string Actor, Parameter;
            internal readonly float Start, End;
            internal readonly int Loops;

            internal Event(EventType type, string actor, string parameter, float start, float end, int loops)
            {
                Type = type;
                Actor = actor;
                Parameter = parameter;
                Start = start;
                End = end;
                Loops = loops;
            }
        }

        internal ChoreoScene Baked { get; private set; }
        internal bool Female { get; private set; }
        internal readonly Event[] Events;

        internal static SourceScene FromBank(ChoreoScene data, string path)
        {
            var events = new List<Event>();
            float duration = 0;
            void Add(string actor, ChoreoEvent e)
            {
                if (!e.active) return;
                events.Add(new Event((EventType)e.type, actor, e.param, e.start, e.end, e.loopCount));
                duration = Mathf.Max(duration, Mathf.Max(e.start, e.end));
            }
            foreach (var e in data.events) Add("", e);
            foreach (var a in data.actors)
                if (a.active)
                    foreach (var channel in a.channels)
                        if (channel.active)
                            foreach (var e in channel.events) Add(a.name, e);
            return new SourceScene(events, duration) { Baked = data,
                Female = path.IndexOf("female", StringComparison.OrdinalIgnoreCase) >= 0 };
        }
        internal readonly float Duration;

        private SourceScene(List<Event> events, float duration)
        {
            Events = events.OrderBy(evt => evt.Start).ToArray();
            Duration = duration;
        }

        internal sealed class Image
        {
            private readonly byte[] data;
            private readonly int entryOffset, entryCount, stringCount;
            private readonly Dictionary<string, SourceScene> scenes = new(StringComparer.OrdinalIgnoreCase);

            internal Image(byte[] data)
            {
                this.data = data;
                if (data == null || data.Length < 20 || Number(0) != 0x46495356 || Number(4) != 2) return;
                int count = Number(8), strings = Number(12), offset = Number(16);
                if (offset < 20 || offset > data.Length || count < 1 || count > (data.Length - offset) / 16 ||
                    strings < 0 || strings > (offset - 20) / 4) return;
                entryOffset = offset;
                entryCount = count;
                stringCount = strings;
            }

            internal SourceScene Find(string name)
            {
                if (entryCount == 0 || string.IsNullOrWhiteSpace(name)) return null;
                name = SourceContent.Normalize(name);
                if (!name.StartsWith("scenes/", StringComparison.Ordinal)) name = "scenes/" + name;
                if (!name.EndsWith(".vcd", StringComparison.Ordinal)) name += ".vcd";
                if (scenes.TryGetValue(name, out var scene)) return scene;
                uint hash = PathHash(name);
                int low = 0, high = entryCount;
                while (low < high)
                {
                    int mid = low + (high - low) / 2;
                    int offset = entryOffset + mid * 16;
                    uint candidate = BitConverter.ToUInt32(data, offset);
                    if (candidate == hash)
                    {
                        try { scene = ReadScene(Number(offset + 4), Number(offset + 8), Number(offset + 12)); }
                        catch (IOException error) { Log.Warn($"[Source] Could not read scene {name}: {error.Message}"); }
                        break;
                    }
                    if (candidate < hash) low = mid + 1;
                    else high = mid;
                }
                scenes.Add(name, scene);
                return scene;
            }

            private SourceScene ReadScene(int offset, int length, int summary)
            {
                if (length < 10 || offset < 0 || offset > data.Length - length || summary < 0 || summary > data.Length - 4)
                    throw new InvalidDataException("Invalid Source scene index.");
                float duration = Mathf.Clamp(Number(summary) * .001f, 0, 3600f);
                byte[] bytes = data;
                if (Number(offset) == 0x414d5a4c)
                {
                    bytes = SourceLzma.Decode(data, offset, length);
                    offset = 0;
                    length = bytes.Length;
                }
                using var stream = new MemoryStream(bytes, offset, length, false);
                using var reader = new BinaryReader(stream);
                if (reader.ReadUInt32() != 0x64637662 || reader.ReadByte() != 4)
                    throw new InvalidDataException("Unsupported binary VCD version.");
                reader.ReadUInt32();
                var events = new List<Event>();
                int globals = reader.ReadByte();
                for (int i = 0; i < globals; i++) AddEvent(events, "", reader);
                int actors = reader.ReadByte();
                for (int i = 0; i < actors; i++)
                {
                    string actor = ReadString(reader.ReadUInt16());
                    int channels = reader.ReadByte();
                    var actorEvents = new List<Event>();
                    for (int channel = 0; channel < channels; channel++)
                    {
                        reader.ReadUInt16();
                        int count = reader.ReadByte();
                        var channelEvents = new List<Event>();
                        for (int j = 0; j < count; j++) AddEvent(channelEvents, actor, reader);
                        if (reader.ReadByte() != 0) actorEvents.AddRange(channelEvents);
                    }
                    if (reader.ReadByte() != 0) events.AddRange(actorEvents);
                }
                return new SourceScene(events, duration);
            }

            private void AddEvent(List<Event> events, string actor, BinaryReader reader)
            {
                var type = (EventType)reader.ReadByte();
                reader.ReadUInt16();
                float start = reader.ReadSingle(), end = reader.ReadSingle();
                string parameter = ReadString(reader.ReadUInt16());
                Skip(reader, 4);
                Skip(reader, reader.ReadByte() * 5);
                bool active = (reader.ReadByte() & 8) != 0;
                Skip(reader, 4);
                Skip(reader, reader.ReadByte() * 3);
                Skip(reader, reader.ReadByte() * 3);
                Skip(reader, reader.ReadByte() * 4);
                Skip(reader, reader.ReadByte() * 4);
                if (type == EventType.Gesture) Skip(reader, 4);
                if (reader.ReadByte() == 1) Skip(reader, 4);
                int tracks = reader.ReadByte();
                for (int i = 0; i < tracks; i++)
                {
                    Skip(reader, 2);
                    bool stereo = (reader.ReadByte() & 2) != 0;
                    Skip(reader, 8);
                    Skip(reader, reader.ReadUInt16() * 7);
                    if (stereo) Skip(reader, reader.ReadUInt16() * 7);
                }
                int loops = type == EventType.Loop ? reader.ReadSByte() : 0;
                if (type == EventType.Speak) Skip(reader, 4);
                if (active && float.IsFinite(start) && float.IsFinite(end))
                    events.Add(new Event(type, actor, parameter, start, end, loops));
            }

            private static void Skip(BinaryReader reader, int length)
            {
                if (length > reader.BaseStream.Length - reader.BaseStream.Position)
                    throw new EndOfStreamException("Truncated binary VCD event.");
                reader.BaseStream.Position += length;
            }

            private int Number(int offset) => BitConverter.ToInt32(data, offset);

            private string ReadString(int index)
            {
                if (index >= stringCount) return "";
                int start = Number(20 + index * 4);
                if (start < 0 || start >= entryOffset) return "";
                int end = Array.IndexOf(data, (byte)0, start, entryOffset - start);
                return end < 0 ? "" : Encoding.UTF8.GetString(data, start, end - start);
            }

            private static uint PathHash(string name)
            {
                uint crc = uint.MaxValue;
                foreach (byte value in Encoding.UTF8.GetBytes(name.Replace('/', '\\')))
                {
                    crc ^= value;
                    for (int bit = 0; bit < 8; bit++)
                        crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0);
                }
                return ~crc;
            }
        }
    }
}
