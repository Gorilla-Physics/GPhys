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

namespace GPhys.Types.Blobulator
{
    public partial class GelSprayer
    {
        public byte[] CaptureNetworkState()
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(m_Blobs.Count);
            writer.Write(m_Accumulator);
            writer.Write(TotalLanded); writer.Write(TotalSplatted);
            foreach (var blob in m_Blobs)
            {
                writer.Write(blob.Position.x); writer.Write(blob.Position.y); writer.Write(blob.Position.z);
                writer.Write(blob.Velocity.x); writer.Write(blob.Velocity.y); writer.Write(blob.Velocity.z);
                writer.Write(blob.Radius); writer.Write(blob.Age); writer.Write(blob.Stuck);
            }
            return stream.ToArray();
        }

        public bool ApplyNetworkState(byte[] bytes)
        {
            if (bytes == null || bytes.Length > 64 * 1024) return false;
            try
            {
                using var stream = new MemoryStream(bytes, false);
                using var reader = new BinaryReader(stream);
                int count = reader.ReadInt32();
                float accumulator = reader.ReadSingle();
                int landed = reader.ReadInt32(), splatted = reader.ReadInt32();
                if (count is < 0 or > 1024 || bytes.Length != 16 + count * 33 ||
                    !float.IsFinite(accumulator) || accumulator is < 0f or > 1f || landed < 0 || splatted < 0) return false;
                var blobs = new List<Blob>(count);
                for (int i = 0; i < count; i++)
                {
                    var blob = new Blob
                    {
                        Position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                        Velocity = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                        Radius = reader.ReadSingle(), Age = reader.ReadSingle(), Stuck = reader.ReadBoolean()
                    };
                    if (!float.IsFinite(blob.Position.sqrMagnitude) || blob.Position.sqrMagnitude > 1e12f ||
                        !float.IsFinite(blob.Velocity.sqrMagnitude) || blob.Velocity.sqrMagnitude > 1e8f ||
                        !float.IsFinite(blob.Radius) || blob.Radius is < 0f or > 100f ||
                        !float.IsFinite(blob.Age) || blob.Age < 0f) return false;
                    blobs.Add(blob);
                }
                m_Blobs.Clear(); m_Blobs.AddRange(blobs);
                m_Accumulator = accumulator;
                TotalLanded = landed; TotalSplatted = splatted;
                RemotePlayback = true;
                UpdateRendererParticles();
                return true;
            }
            catch (Exception error) when (error is IOException or ArgumentException) { return false; }
        }
    }
}
