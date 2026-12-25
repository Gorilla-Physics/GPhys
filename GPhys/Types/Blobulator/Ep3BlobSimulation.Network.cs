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
using UnityEngine;

namespace GPhys.Types.Blobulator
{
    public partial class Ep3BlobSimulation
    {
        public bool RemotePlayback { get; set; }
        public const int MaxNetworkParticles = 1024;

        public byte[] CaptureNetworkState()
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write((ushort)m_Count);
            writer.Write(m_Time);
            writer.Write(ParticleRadius);
            writer.Write(m_Dead);
            writer.Write(m_DeathStart);
            writer.Write((byte)m_StalkState);
            writer.Write(m_Root);
            for (int i = 0; i < m_Count; i++)
            {
                WriteVector(writer, m_Pos[i]);
                writer.Write((byte)m_Type[i]);
                writer.Write(m_Brain[i]);
                writer.Write(m_Parent[i]);
                writer.Write(m_BirthTime[i]);
                writer.Write(m_DeathTime[i]);
                writer.Write(m_CoreField[i]);
                WritePulse(writer, m_Pulse[i]);
                var segments = m_ArmSegments[i];
                int count = Mathf.Min(segments?.Count ?? 0, 32);
                writer.Write((byte)count);
                for (int j = 0; j < count; j++)
                {
                    var segment = segments[j];
                    writer.Write(segment.Start);
                    writer.Write(segment.Length);
                    WritePulse(writer, segment.Pulse);
                }
            }
            return stream.ToArray();
        }

        public bool ApplyNetworkState(byte[] bytes)
        {
            if (bytes == null || bytes.Length > 512 * 1024) return false;
            try
            {
                using var stream = new MemoryStream(bytes, false);
                using var reader = new BinaryReader(stream);
                int count = reader.ReadUInt16();
                if (count > MaxNetworkParticles) return false;
                float time = ReadFinite(reader), radius = ReadFinite(reader);
                if (time < 0f || radius is <= 0f or > 100f) return false;
                bool dead = reader.ReadBoolean();
                float death = ReadFinite(reader);
                byte state = reader.ReadByte();
                int root = reader.ReadInt32();
                long particleOffset = stream.Position;
                if (state > (byte)Ep3BlobStalkState.Lunging || root < -1 || root >= count && count > 0) return false;
                for (int i = 0; i < count; i++) ReadParticle(reader, count, i, false);
                if (stream.Position != stream.Length) return false;
                EnsureRenderers();
                Reserve(count);
                m_Count = count;
                m_Time = time;
                ParticleRadius = radius;
                m_Dead = dead;
                m_DeathStart = death;
                m_StalkState = (Ep3BlobStalkState)state;
                m_Root = root;
                stream.Position = particleOffset;
                for (int i = 0; i < count; i++) ReadParticle(reader, count, i, true);
                m_Initialized = true;
                RemotePlayback = true;
                UpdateStats();
                UpdateArmature(0f);
                UpdateRenderers();
                return true;
            }
            catch (Exception error) when (error is IOException or ArgumentException or OverflowException)
            {
                return false;
            }
        }

        void ReadParticle(BinaryReader reader, int count, int index, bool apply)
        {
            var position = new Vector3(ReadFinite(reader), ReadFinite(reader), ReadFinite(reader));
            byte type = reader.ReadByte();
            bool brain = reader.ReadBoolean();
            int parent = reader.ReadInt32();
            float birth = ReadFinite(reader), death = ReadFinite(reader), core = ReadFinite(reader);
            Vector4 pulse = ReadPulse(reader);
            int segments = reader.ReadByte();
            if (type > (byte)Ep3BlobParticleType.Tentacle || parent < -1 || parent >= count || segments > 32 ||
                core is < 0f or > 1f || position.sqrMagnitude > 1e14f) throw new InvalidDataException();
            if (apply)
            {
                m_Pos[index] = position;
                m_Type[index] = (Ep3BlobParticleType)type;
                m_Brain[index] = brain;
                m_Parent[index] = parent;
                m_BirthTime[index] = birth;
                m_DeathTime[index] = death;
                m_CoreField[index] = core;
                m_Pulse[index] = pulse;
                if (m_ArmSegments[index] == null) m_ArmSegments[index] = new System.Collections.Generic.List<ArmSegment>();
                m_ArmSegments[index].Clear();
            }
            for (int j = 0; j < segments; j++)
            {
                int start = reader.ReadInt32();
                float length = ReadFinite(reader);
                Vector4 segmentPulse = ReadPulse(reader);
                if (start < 0 || start >= count || length is < 0f or > 1.01f) throw new InvalidDataException();
                if (apply) m_ArmSegments[index].Add(new ArmSegment { Start = start, Length = length, Pulse = segmentPulse });
            }
        }

        static float ReadFinite(BinaryReader reader)
        {
            float number = reader.ReadSingle();
            if (!float.IsFinite(number)) throw new InvalidDataException();
            return number;
        }

        static Vector4 ReadPulse(BinaryReader reader) =>
            new Vector4(ReadFinite(reader), ReadFinite(reader), ReadFinite(reader), ReadFinite(reader));
        static void WriteVector(BinaryWriter writer, Vector3 point)
        {
            writer.Write(point.x); writer.Write(point.y); writer.Write(point.z);
        }
        static void WritePulse(BinaryWriter writer, Vector4 pulse)
        {
            writer.Write(pulse.x); writer.Write(pulse.y); writer.Write(pulse.z); writer.Write(pulse.w);
        }
    }
}
