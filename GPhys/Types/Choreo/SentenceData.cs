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
using System.IO;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Choreo
{
    [Serializable]
    public readonly struct Phone
    {
        public readonly int Code;
        public readonly string Name;
        public readonly float Start, End, Volume;
        public Phone(int code, string name, float start, float end, float volume = 1)
        { Code = code; Name = name; Start = start; End = end; Volume = volume; }
    }
    [Serializable]
    public readonly struct WordSpan
    {
        public readonly string Text;
        public readonly float Start, End;
        public readonly int First, Count;
        public WordSpan(string text, float start, float end, int first, int count)
        { Text = text; Start = start; End = end; First = first; Count = count; }
    }
    [Serializable]
    public readonly struct Emphasis
    {
        public readonly float Time, Value;
        public Emphasis(float time, float value) { Time = time; Value = value; }
    }

    [Serializable]
    public sealed class SentenceData
    {
        public readonly string Text;
        public readonly bool VoiceDuck;
        public readonly uint Checksum;
        readonly Phone[] phones;
        readonly WordSpan[] words;
        readonly Emphasis[] points;
        readonly float[] endBounds;
        public ReadOnlySpan<Phone> Phones => phones;
        public ReadOnlySpan<WordSpan> Words => words;
        public ReadOnlySpan<Emphasis> Points => points;

        public SentenceData(Phone[] phones, WordSpan[] words = null, Emphasis[] points = null,
            string text = "", bool duck = false, uint checksum = 0)
        {
            this.phones = (Phone[])phones.Clone();
            this.words = words == null ? Array.Empty<WordSpan>() : (WordSpan[])words.Clone();
            this.points = points == null ? Array.Empty<Emphasis>() : (Emphasis[])points.Clone();
            Text = text; VoiceDuck = duck; Checksum = checksum;
            endBounds = new float[phones.Length];
            float bound = float.NegativeInfinity;
            for (int i = 0; i < phones.Length; i++) endBounds[i] = bound = Math.Max(bound, phones[i].End);
            foreach (var w in this.words)
                if (w.First < 0 || w.Count < 0 || w.First > phones.Length - w.Count) throw new InvalidDataException("bad word span");
        }

        internal int FirstEndingAfter(float t)
        {
            int l = 0, r = phones.Length;
            while (l < r) { int m = (l + r) / 2; if (endBounds[m] <= t) l = m + 1; else r = m; }
            return l;
        }

        Emphasis At(int i, float end) => i < 0 ? new Emphasis(0, .5f) : i >= points.Length ? new Emphasis(end, .5f) : points[i];
        public float Intensity(float time, float duration)
        {
            if (points.Length == 0 || time < 0 || time > duration) return .5f;
            int l = 0, r = points.Length;
            while (l < r) { int m = (l + r) / 2; if (points[m].Time < time) l = m + 1; else r = m; }
            var a = At(l - 1, duration); var b = At(l, duration);
            float t = Mathf.Clamp01((time - a.Time) / Mathf.Clamp(b.Time - a.Time, .01f, 1));
            return Mathf.Clamp01(Curves.Catmull(At(l - 2, duration).Value, a.Value, b.Value, At(l + 1, duration).Value, t));
        }

        public byte[] ToBytes()
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write(0x01534647); w.Write(Text); w.Write(VoiceDuck); w.Write(Checksum);
            w.Write(phones.Length);
            foreach (var v in phones) { w.Write(v.Code); w.Write(v.Name ?? ""); w.Write(v.Start); w.Write(v.End); w.Write(v.Volume); }
            w.Write(words.Length);
            foreach (var v in words) { w.Write(v.Text); w.Write(v.Start); w.Write(v.End); w.Write(v.First); w.Write(v.Count); }
            w.Write(points.Length);
            foreach (var v in points) { w.Write(v.Time); w.Write(v.Value); }
            return stream.ToArray();
        }

        public static SentenceData FromBytes(byte[] data)
        {
            using var r = new BinaryReader(new MemoryStream(data, false));
            int Count(int stride)
            {
                int n = r.ReadInt32();
                if (n < 0 || n > (data.Length - r.BaseStream.Position) / stride) throw new InvalidDataException("bad sentence count");
                return n;
            }
            if (r.ReadInt32() != 0x01534647) throw new InvalidDataException("bad sentence version");
            string text = r.ReadString(); bool duck = r.ReadBoolean(); uint crc = r.ReadUInt32();
            var p = new Phone[Count(17)];
            for (int i = 0; i < p.Length; i++) p[i] = new Phone(r.ReadInt32(), r.ReadString(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var words = new WordSpan[Count(17)];
            for (int i = 0; i < words.Length; i++) words[i] = new WordSpan(r.ReadString(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32());
            var e = new Emphasis[Count(8)];
            for (int i = 0; i < e.Length; i++) e[i] = new Emphasis(r.ReadSingle(), r.ReadSingle());
            return new SentenceData(p, words, e, text, duck, crc);
        }
    }
}
