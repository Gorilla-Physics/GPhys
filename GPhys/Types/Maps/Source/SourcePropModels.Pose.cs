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

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourcePropModels
    {
        private static Matrix4x4[] ReadIdlePose(byte[] mdl)
        {
            const int staticProp = 0x10, deltaSequence = 0x04, boneSize = 216;
            int count = Int(mdl, 156), bones = Int(mdl, 160);
            int animCount = Int(mdl, 180), animations = Int(mdl, 184);
            int sequences = Int(mdl, 192);
            if ((Int(mdl, 152) & staticProp) != 0 || count is < 1 or > 256 ||
                bones < 0 || bones > mdl.Length - count * boneSize ||
                Int(mdl, 188) < 1 || sequences < 0 || sequences > mdl.Length - 212 ||
                (Int(mdl, sequences + 12) & deltaSequence) != 0)
                return null;

            int blend = sequences + Int(mdl, sequences + 60);
            if (blend < 0 || blend > mdl.Length - 2) return null;
            int index = BitConverter.ToInt16(mdl, blend);
            if (index < 0 || index >= animCount || index > mdl.Length / 100) return null;
            int anim = animations + index * 100;
            if (anim < 0 || anim > mdl.Length - 100 || Int(mdl, anim + 16) != 1 ||
                Int(mdl, anim + 52) != 0 || (Int(mdl, anim + 12) & deltaSequence) != 0)
                return null;

            int dataOffset = Int(mdl, anim + 56);
            if (dataOffset <= 0 || dataOffset > mdl.Length - anim - 4) return null;
            var positions = new Vector3[count];
            var rotations = new Quaternion[count];
            for (int i = 0; i < count; i++)
            {
                int at = bones + i * boneSize;
                positions[i] = Vector(mdl, at + 32);
                rotations[i] = new Quaternion(Float(mdl, at + 44), Float(mdl, at + 48),
                    Float(mdl, at + 52), Float(mdl, at + 56));
            }

            for (int at = anim + dataOffset; at <= mdl.Length - 4;)
            {
                int bone = mdl[at], flags = mdl[at + 1], next = BitConverter.ToInt16(mdl, at + 2);
                if (bone == 255) break;
                if (bone >= count) return null;
                const int rawPosition = 1, rawRotation = 2, rawRotation64 = 32;
                if ((flags & ~(rawPosition | rawRotation | rawRotation64)) != 0) return null;
                int payload = at + 4;
                int rotationSize = (flags & rawRotation64) != 0 ? 8 : (flags & rawRotation) != 0 ? 6 : 0;
                int positionSize = (flags & rawPosition) != 0 ? 6 : 0;
                if (payload > mdl.Length - rotationSize - positionSize) return null;
                if (rotationSize != 0) rotations[bone] = ReadRotation(mdl, payload, rotationSize);
                if (positionSize != 0)
                {
                    int start = payload + rotationSize;
                    positions[bone] = new Vector3(Mathf.HalfToFloat((ushort)Short(mdl, start)),
                        Mathf.HalfToFloat((ushort)Short(mdl, start + 2)), Mathf.HalfToFloat((ushort)Short(mdl, start + 4)));
                }
                if (next == 0) break;
                if (next < 4 + rotationSize + positionSize || next > mdl.Length - at - 4) return null;
                at += next;
            }

            var world = new Matrix4x4[count];
            var skin = new Matrix4x4[count];
            for (int i = 0; i < count; i++)
            {
                int at = bones + i * boneSize;
                int parent = Int(mdl, at + 4);
                if (parent >= i || parent < -1) return null;
                var local = Matrix4x4.TRS(positions[i], rotations[i], Vector3.one);
                world[i] = parent >= 0 ? world[parent] * local : local;
                var inverseBind = Matrix4x4.identity;
                for (int row = 0; row < 3; row++)
                    inverseBind.SetRow(row, new Vector4(Float(mdl, at + 96 + row * 16), Float(mdl, at + 100 + row * 16),
                        Float(mdl, at + 104 + row * 16), Float(mdl, at + 108 + row * 16)));
                skin[i] = world[i] * inverseBind;
            }
            return skin;
        }

        // where every bone really is in the pose the mesh gets drawn in.
        private Dictionary<string, Matrix4x4> BoneWorlds(string name)
        {
            var worlds = new Dictionary<string, Matrix4x4>(StringComparer.OrdinalIgnoreCase);
            if (content.Read(name) is not { Length: > 320 } mdl) return worlds;
            var skin = ReadIdlePose(mdl) ?? DecodeIdlePose(name, mdl);
            int count = Int(mdl, 156), bones = Int(mdl, 160);
            for (int i = 0; i < count; i++)
            {
                int at = bones + i * 216;
                var inverse = Matrix4x4.identity;
                for (int row = 0; row < 3; row++)
                    inverse.SetRow(row, new Vector4(Float(mdl, at + 96 + row * 16), Float(mdl, at + 100 + row * 16),
                        Float(mdl, at + 104 + row * 16), Float(mdl, at + 108 + row * 16)));
                worlds[SourceBsp.NameAt(mdl, at + Int(mdl, at))] = skin != null ? skin[i] * inverse.inverse : inverse.inverse;
            }
            return worlds;
        }

        // the "bone_followers" list some models carry. pieces that are not on it never touch anybody.
        private List<string> BoneFollowers(string name)
        {
            var followers = new List<string>();
            if (content.Read(name) is not { Length: > 320 } mdl) return followers;
            int offset = Int(mdl, 312), size = Int(mdl, 316);
            if (offset <= 0 || size <= 0 || offset > mdl.Length - size) return followers;
            var tokens = GoldSrc.MapKeyValues.Tokenize(System.Text.Encoding.UTF8.GetString(mdl, offset, size).TrimEnd('\0'));
            int at = tokens.FindIndex(token => token.Equals("bone_followers", StringComparison.OrdinalIgnoreCase));
            if (at < 0 || at + 1 >= tokens.Count || tokens[at + 1] != "{") return followers;
            for (int i = at + 2; i + 1 < tokens.Count && tokens[i] != "}"; i += 2) followers.Add(tokens[i + 1]);
            return followers;
        }

        internal static Quaternion ReadRotation(byte[] mdl, int offset, int size)
        {
            float x, y, z;
            bool negative;
            if (size == 8)
            {
                ulong packed = BitConverter.ToUInt64(mdl, offset);
                x = ((int)(packed & 0x1fffff) - 1048576) / 1048576.5f;
                y = ((int)(packed >> 21 & 0x1fffff) - 1048576) / 1048576.5f;
                z = ((int)(packed >> 42 & 0x1fffff) - 1048576) / 1048576.5f;
                negative = (packed >> 63) != 0;
            }
            else
            {
                int packedZ = Short(mdl, offset + 4);
                x = (Short(mdl, offset) - 32768) / 32768f;
                y = (Short(mdl, offset + 2) - 32768) / 32768f;
                z = ((packedZ & 0x7fff) - 16384) / 16384f;
                negative = (packedZ & 0x8000) != 0;
            }
            float w = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x - y * y - z * z));
            return new Quaternion(x, y, z, negative ? -w : w);
        }

        private static void ApplyPose(Matrix4x4[] pose, byte[] vvd, int offset, ref Vector3 point, ref Vector3 normal)
        {
            Vector3 skinned = Vector3.zero, direction = Vector3.zero;
            float total = 0f;
            for (int i = 0; i < Math.Min(3, (int)vvd[offset + 15]); i++)
            {
                int bone = vvd[offset + 12 + i];
                float weight = Float(vvd, offset + 4 * i);
                if (bone >= pose.Length || weight <= 0f) continue;
                skinned += pose[bone].MultiplyPoint3x4(point) * weight;
                direction += pose[bone].MultiplyVector(normal) * weight;
                total += weight;
            }
            if (total <= 0f) return;
            point = skinned / total;
            normal = direction.normalized;
        }
    }
}
