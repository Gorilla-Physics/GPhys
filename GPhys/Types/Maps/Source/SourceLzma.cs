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

namespace GPhys.Types.Maps.Source
{
    internal static class SourceLzma
    {
        internal static byte[] Decode(byte[] bytes, int start, int length)
        {
            if (length < 22 || start < 0 || start > bytes.Length - length)
                throw new InvalidDataException("Invalid Source LZMA block.");
            int size = BitConverter.ToInt32(bytes, start + 4);
            int compressed = BitConverter.ToInt32(bytes, start + 8);
            int properties = bytes[start + 12];
            if (size < 1 || size > 16 * 1024 * 1024 || compressed != length - 17 || properties >= 225)
                throw new InvalidDataException("Invalid Source LZMA dimensions.");

            int literalBits = properties % 9, literalMask = (1 << (properties / 9 % 5)) - 1;
            int positionMask = (1 << (properties / 45)) - 1;
            var coder = new RangeDecoder(bytes, start + 17, start + length);
            var literal = Model(768 << (literalBits + properties / 9 % 5));
            var matches = Model(12 * 16);
            var repeats = Model(12);
            var repeat0 = Model(12);
            var repeat1 = Model(12);
            var repeat2 = Model(12);
            var shortRepeat = Model(12 * 16);
            var matchLength = new LengthModel();
            var repeatLength = new LengthModel();
            var slots = Model(4 * 64);
            var distanceBits = Model(114);
            var alignment = Model(16);
            var output = new byte[size];
            uint distance = 0, older1 = 0, older2 = 0, older3 = 0;
            int state = 0, position = 0;
            while (position < output.Length)
            {
                int positionState = position & positionMask;
                if (coder.Bit(matches, state * 16 + positionState) == 0)
                {
                    int previous = position > 0 ? output[position - 1] : 0;
                    int context = ((position & literalMask) << literalBits) + (previous >> (8 - literalBits));
                    int offset = context * 768, symbol = 1;
                    if (state >= 7)
                    {
                        int match = output[BackReference(distance)];
                        while (symbol < 256)
                        {
                            int expected = (match >> 7) & 1;
                            match <<= 1;
                            int bit = coder.Bit(literal, offset + ((1 + expected) << 8) + symbol);
                            symbol = (symbol << 1) | bit;
                            if (expected != bit) break;
                        }
                    }
                    while (symbol < 256) symbol = (symbol << 1) | coder.Bit(literal, offset + symbol);
                    output[position++] = (byte)symbol;
                    state = state < 4 ? 0 : state < 10 ? state - 3 : state - 6;
                    continue;
                }

                int count;
                if (coder.Bit(repeats, state) == 1)
                {
                    if (coder.Bit(repeat0, state) == 0)
                    {
                        if (coder.Bit(shortRepeat, state * 16 + positionState) == 0)
                        {
                            output[position] = output[BackReference(distance)];
                            position++;
                            state = state < 7 ? 9 : 11;
                            continue;
                        }
                    }
                    else
                    {
                        uint selected;
                        if (coder.Bit(repeat1, state) == 0) selected = older1;
                        else
                        {
                            if (coder.Bit(repeat2, state) == 0) selected = older2;
                            else { selected = older3; older3 = older2; }
                            older2 = older1;
                        }
                        older1 = distance;
                        distance = selected;
                    }
                    count = repeatLength.Read(coder, positionState);
                    state = state < 7 ? 8 : 11;
                }
                else
                {
                    older3 = older2;
                    older2 = older1;
                    older1 = distance;
                    count = matchLength.Read(coder, positionState);
                    state = state < 7 ? 7 : 10;
                    int slot = coder.Tree(slots, Math.Min(count, 3) * 64, 6);
                    distance = (uint)slot;
                    if (slot >= 4)
                    {
                        int bits = (slot >> 1) - 1;
                        distance = (uint)(2 | (slot & 1)) << bits;
                        distance += slot < 14 ? coder.Reverse(distanceBits, (int)distance - slot - 1, bits) :
                            (coder.Direct(bits - 4) << 4) + coder.Reverse(alignment, 0, 4);
                    }
                }
                count += 2;
                int source = BackReference(distance);
                if (count > output.Length - position) throw new InvalidDataException("Source LZMA match exceeds the block.");
                for (int i = 0; i < count; i++) output[position++] = output[source++];
            }
            return output;

            int BackReference(uint offset) => offset < (uint)position ? position - (int)offset - 1 :
                throw new InvalidDataException("Invalid Source LZMA match distance.");
        }

        private static ushort[] Model(int size)
        {
            var model = new ushort[size];
            Array.Fill(model, (ushort)1024);
            return model;
        }

        private sealed class LengthModel
        {
            private readonly ushort[] choice = Model(2), low = Model(128), middle = Model(128), high = Model(256);
            internal int Read(RangeDecoder decoder, int position) => decoder.Bit(choice, 0) == 0 ? decoder.Tree(low, position * 8, 3) :
                decoder.Bit(choice, 1) == 0 ? 8 + decoder.Tree(middle, position * 8, 3) : 16 + decoder.Tree(high, 0, 8);
        }

        private sealed class RangeDecoder
        {
            private readonly byte[] data;
            private readonly int end;
            private int at;
            private uint range = uint.MaxValue, code;

            internal RangeDecoder(byte[] data, int start, int end)
            {
                this.data = data;
                this.end = end;
                at = start;
                for (int i = 0; i < 5; i++) code = (code << 8) | Read();
            }

            internal int Bit(ushort[] model, int index)
            {
                uint probability = model[index], bound = (range >> 11) * probability;
                int bit = 0;
                if (code < bound)
                {
                    range = bound;
                    model[index] = (ushort)(probability + ((2048 - probability) >> 5));
                }
                else
                {
                    range -= bound;
                    code -= bound;
                    model[index] = (ushort)(probability - (probability >> 5));
                    bit = 1;
                }
                Normalize();
                return bit;
            }

            internal int Tree(ushort[] model, int offset, int bits)
            {
                int node = 1;
                for (int i = 0; i < bits; i++) node = (node << 1) | Bit(model, offset + node);
                return node - (1 << bits);
            }

            internal uint Reverse(ushort[] model, int offset, int bits)
            {
                int node = 1;
                uint result = 0;
                for (int i = 0; i < bits; i++)
                {
                    int bit = Bit(model, offset + node);
                    node = (node << 1) | bit;
                    result |= (uint)bit << i;
                }
                return result;
            }

            internal uint Direct(int bits)
            {
                uint result = 0;
                for (int i = 0; i < bits; i++)
                {
                    range >>= 1;
                    uint bit = code >= range ? 1u : 0u;
                    code -= range * bit;
                    result = (result << 1) | bit;
                    Normalize();
                }
                return result;
            }

            private uint Read() => at < end ? data[at++] : throw new EndOfStreamException("Incomplete Source LZMA range stream.");

            private void Normalize()
            {
                if (range >= (1u << 24)) return;
                range <<= 8;
                code = (code << 8) | Read();
            }
        }
    }
}
