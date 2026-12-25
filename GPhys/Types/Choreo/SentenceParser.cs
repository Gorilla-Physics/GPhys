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
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Globalization;

namespace GPhys.Types.Choreo
{
    public static class SentenceParser
    {
        public static SentenceData FromWave(ReadOnlySpan<byte> wav)
        {
            if (!RiffWavReader.TryRead(wav, out var wave, out var reason)) throw new InvalidDataException(reason);
            return Parse(wave.Vdat);
        }

        public static SentenceData Parse(ReadOnlySpan<byte> raw)
        {
            if (raw.IsEmpty) throw new InvalidDataException("empty vdat");
            if (raw[0] == 1 || raw[0] == 4 || raw[0] == 5) return CacheRestore(raw.ToArray());
            var tokens = Tokens(raw);
            int index = 0;
            string Next() => index < tokens.Length ? tokens[index++] : throw new InvalidDataException("unexpected end of sentence");
            bool Take(string s)
            {
                if (index >= tokens.Length || !string.Equals(tokens[index], s, StringComparison.OrdinalIgnoreCase)) return false;
                index++; return true;
            }
            void Need(string s) { if (!Take(s)) throw new InvalidDataException("expected " + s); }
            float Number() => float.Parse(Next(), CultureInfo.InvariantCulture);
            int Integer() => int.Parse(Next(), CultureInfo.InvariantCulture);
            Need("VERSION");
            if (Number() != 1) throw new InvalidDataException("unsupported vdat");
            var words = new List<WordSpan>();
            var phones = new List<Phone>();
            var samples = new List<Emphasis>();
            var text = new StringBuilder();
            bool duck = false;
            uint crc = 0;
            while (index < tokens.Length)
            {
                string section = Next().ToUpperInvariant();
                Need("{");
                switch (section)
                {
                    case "PLAINTEXT":
                        while (!Take("}")) text.Append(Next()).Append(' ');
                        break;
                    case "WORDS":
                        while (!Take("}"))
                        {
                            Need("WORD");
                            string label = Next();
                            float start = Number(), end = Number();
                            int first = phones.Count;
                            Need("{");
                            while (!Take("}"))
                            {
                                Take("PHONEME");
                                int code = Integer();
                                string labelOrTime = Next();
                                if (index + 2 < tokens.Length && (tokens[index + 2] == "}") &&
                                    float.TryParse(labelOrTime, NumberStyles.Float, CultureInfo.InvariantCulture, out float at))
                                    phones.Add(new Phone(code, PhonemeConverter.Name(code), at, Number(), Number()));
                                else phones.Add(new Phone(code, labelOrTime, Number(), Number(), Number()));
                            }
                            words.Add(new WordSpan(label, start, end, first, phones.Count - first));
                        }
                        break;
                    case "EMPHASIS":
                        while (!Take("}")) samples.Add(new Emphasis(Number(), Number()));
                        break;
                    case "OPTIONS":
                        while (!Take("}"))
                        {
                            string key = Next().ToLowerInvariant(), value = Next();
                            if (key == "voice_duck") duck = int.Parse(value, CultureInfo.InvariantCulture) != 0;
                            if (key == "checksum") crc = unchecked((uint)long.Parse(value, CultureInfo.InvariantCulture));
                        }
                        break;
                    default:
                        int depth = 1;
                        while (depth > 0) { string token = Next(); if (token == "{") depth++; if (token == "}") depth--; }
                        break;
                }
            }
            return new SentenceData(phones.ToArray(), words.ToArray(), samples.ToArray(), text.ToString(), duck, crc);
        }

        static string[] Tokens(ReadOnlySpan<byte> data)
        {
            var result = new List<string>();
            int pos = 0, depth = 0;
            bool captions = false;
            while (pos < data.Length)
            {
                while (pos < data.Length && data[pos] <= 32) pos++;
                if (pos == data.Length) break;
                int start = pos;
                while (pos < data.Length && data[pos] > 32) pos++;
                string value = Encoding.UTF8.GetString(data.Slice(start, pos - start));
                if (depth == 0 && value != "{") captions = value.Equals("CLOSECAPTION", StringComparison.OrdinalIgnoreCase);
                if (value == "{") depth++;
                if (value == "}") depth--;
                result.Add(value);
                int n = result.Count;
                if (captions && depth == 2 && n >= 3 && result[n - 3].Equals("PHRASE", StringComparison.OrdinalIgnoreCase))
                {
                    int size = int.Parse(value, CultureInfo.InvariantCulture);
                    if (size < 0 || size >= data.Length - pos) throw new InvalidDataException("truncated caption");
                    pos += 1 + size;
                }
            }
            return result.ToArray();
        }

        public static SentenceData CacheRestore(byte[] data)
        {
            using var r = new BinaryReader(new MemoryStream(data, false));
            byte version = r.ReadByte();
            bool aligned = version == 4, packed = version == 5;
            if (!aligned && !packed && version != 1) throw new InvalidDataException("bad cache version");
            if (aligned) r.ReadBytes(3);
            int Count()
            {
                int n = aligned ? r.ReadInt32() : r.ReadUInt16();
                if (n < 0 || n > (data.Length - r.BaseStream.Position) / 4) throw new InvalidDataException("bad cache count");
                return n;
            }
            float Time() => packed ? r.ReadInt16() * 5f / 1000 : r.ReadSingle();
            var phones = new Phone[Count()];
            for (int i = 0; i < phones.Length; i++)
            {
                int code = packed ? r.ReadByte() : aligned ? r.ReadInt32() : r.ReadUInt16();
                if (packed) code = PhonemeConverter.Unpack((byte)code);
                phones[i] = new Phone(code, PhonemeConverter.Name(code), Time(), Time());
            }
            var points = new Emphasis[Count()];
            for (int i = 0; i < points.Length; i++) points[i] = new Emphasis(Time(), aligned ? r.ReadSingle() : r.ReadInt16() / 32767f);
            bool duck = (aligned ? r.ReadInt32() : r.ReadByte()) != 0;
            return new SentenceData(phones, null, points, "", duck);
        }
    }

    public static class PhonemeConverter
    {
        public static int Index(string name)
        {
            for (int i = 0; i < SourceTables.Phonemes.Length; i++)
                if (string.Equals(name, SourceTables.Phonemes[i].Name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
        public static int Code(string name)
        {
            int i = Index(name);
            return i < 0 ? '_' : SourceTables.Phonemes[i].Code;
        }
        public static string Name(int code)
        {
            foreach (var p in SourceTables.Phonemes) if (p.Code == code) return p.Name;
            return "<sil>";
        }
        public static float Weight(int code)
        {
            foreach (var p in SourceTables.Phonemes) if (p.Code == code) return p.Weight;
            return 1;
        }
        public static float Weight(string name)
        {
            int i = Index(name);
            return i < 0 ? 1 : SourceTables.Phonemes[i].Weight;
        }
        public static byte Pack(int code)
        {
            foreach (var p in SourceTables.Phonemes) if (p.Code == code) return p.Packed;
            return 0;
        }
        public static int Unpack(byte packed)
        {
            foreach (var p in SourceTables.Phonemes) if (p.Packed == packed) return p.Code;
            return '_';
        }
    }

    public readonly ref struct RiffWavReader
    {
        public readonly ReadOnlySpan<byte> Format, Data, Cue, List, Vdat;
        public int Encoding => U16(Format);
        public int Channels => U16(Format.Slice(2));
        public int Frequency => I32(Format.Slice(4));
        public int Bits => U16(Format.Slice(14));
        static int U16(ReadOnlySpan<byte> b) => BinaryPrimitives.ReadUInt16LittleEndian(b);
        static int I32(ReadOnlySpan<byte> b) => BinaryPrimitives.ReadInt32LittleEndian(b);

        RiffWavReader(ReadOnlySpan<byte> fmt, ReadOnlySpan<byte> data, ReadOnlySpan<byte> cue,
            ReadOnlySpan<byte> list, ReadOnlySpan<byte> vdat)
        { Format = fmt; Data = data; Cue = cue; List = list; Vdat = vdat; }

        public static bool TryRead(ReadOnlySpan<byte> bytes, out RiffWavReader wave, out string reason)
        {
            wave = default;
            reason = "bad riff header";
            if (bytes.Length < 12 || I32(bytes) != 0x46464952 || I32(bytes.Slice(8)) != 0x45564157) return false;
            int size = I32(bytes.Slice(4));
            reason = "truncated riff";
            if (size < 4 || size > bytes.Length - 8) return false;
            var rest = bytes.Slice(12, size - 4);
            ReadOnlySpan<byte> fmt = default, data = default, cue = default, list = default, vdat = default;
            bool found = false;
            while (!rest.IsEmpty)
            {
                reason = "truncated chunk";
                if (rest.Length < 8) return false;
                int tag = I32(rest), n = I32(rest.Slice(4));
                rest = rest.Slice(8);
                if (n < 0 || n > rest.Length) return false;
                var part = rest.Slice(0, n);
                switch (tag)
                {
                    case 0x20746d66: fmt = part; break;
                    case 0x61746164: data = part; found = true; break;
                    case 0x20657563: cue = part; break;
                    case 0x5453494c: list = part; break;
                    case 0x54414456: vdat = part; break;
                }
                rest = rest.Slice(n);
                if ((n & 1) != 0 && !rest.IsEmpty) rest = rest.Slice(1);
            }
            reason = "missing or invalid fmt/data";
            if (!found || fmt.Length < 16 || U16(fmt.Slice(2)) == 0 || I32(fmt.Slice(4)) <= 0) return false;
            wave = new RiffWavReader(fmt, data, cue, list, vdat);
            reason = null;
            return true;
        }
    }
}
