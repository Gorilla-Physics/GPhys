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
using GPhys.Types.SourceDsp;

namespace GPhys.Tests.SourceDsp
{
    internal static class Wav
    {
        internal static void Write(string path, SamplePair[] samples, int count, int sampleRate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));

            using FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            using BinaryWriter w = new BinaryWriter(fs);

            int dataBytes = count * 2 * 2;

            w.Write(new[] { 'R', 'I', 'F', 'F' });
            w.Write(36 + dataBytes);
            w.Write(new[] { 'W', 'A', 'V', 'E' });

            w.Write(new[] { 'f', 'm', 't', ' ' });
            w.Write(16);
            w.Write((short)1);
            w.Write((short)2);
            w.Write(sampleRate);
            w.Write(sampleRate * 2 * 2);
            w.Write((short)4);
            w.Write((short)16);

            w.Write(new[] { 'd', 'a', 't', 'a' });
            w.Write(dataBytes);

            for (int i = 0; i < count; i++)
            {
                w.Write((short)Math.Clamp(samples[i].Left, -32768, 32767));
                w.Write((short)Math.Clamp(samples[i].Right, -32768, 32767));
            }
        }
    }
}
