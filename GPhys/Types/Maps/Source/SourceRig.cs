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
using Object = UnityEngine.Object;

namespace GPhys.Types.Maps.Source
{
    // studio model skeleton straight from the mdl. bone_setup.cpp and studio.h, minus everything a prop never needs.
    internal sealed class SourceRigData
    {
        private const int Looping = 1, Delta = 4, AutoPlay = 8, Post = 16;

        internal struct Bone
        {
            internal string Name;
            internal int Parent;
            internal Vector3 Position, Euler, PositionScale, EulerScale;
            internal Quaternion Rotation;
            internal Matrix4x4 InverseBind;
        }

        internal struct Attachment
        {
            internal string Name;
            internal int Bone;
            internal Matrix4x4 Local;
        }

        internal struct PoseParam
        {
            internal string Name;
            internal float Start, End, Loop;
        }

        private readonly byte[] mdl;
        private readonly byte[] blocks;
        internal readonly Bone[] Bones;
        internal readonly Attachment[] Attachments;
        internal readonly PoseParam[] Params;
        internal readonly int SequenceCount;
        // $includemodel. the animations live in somebody else's mdl and only the bone names have to agree.
        private readonly List<(SourceRigData Data, int First, int[] Bones, int[] Params)> includes = new();
        private readonly int own;
        private readonly int sequences, animations, animationCount, blockTable, blockCount;

        internal SourceRigData(byte[] mdl, Func<string, byte[]> read)
        {
            this.mdl = mdl;
            int count = Int(156), at = Int(160);
            if (count is < 1 or > 256 || at < 0 || at > mdl.Length - count * 216) throw new ArgumentException("bad bone table");
            Bones = new Bone[count];
            for (int i = 0; i < count; i++, at += 216)
            {
                var bind = Matrix4x4.identity;
                for (int row = 0; row < 3; row++) bind.SetRow(row, Row(at + 96 + row * 16));
                Bones[i] = new Bone
                {
                    Name = Text(at + Int(at)), Parent = Int(at + 4), Position = Vec(at + 32),
                    Rotation = new Quaternion(Single(at + 44), Single(at + 48), Single(at + 52), Single(at + 56)),
                    Euler = Vec(at + 60), PositionScale = Vec(at + 72), EulerScale = Vec(at + 84), InverseBind = bind
                };
                if (Bones[i].Parent >= i) throw new ArgumentException("bone parents out of order");
            }
            animationCount = Int(180);
            animations = Int(184);
            own = SequenceCount = Mathf.Max(0, Int(188));
            sequences = Int(192);
            if (animations < 0 || animations > mdl.Length - animationCount * 100L || sequences > mdl.Length - own * 212L)
                throw new ArgumentException("bad sequence table");
            Attachments = new Attachment[Mathf.Clamp(Int(240), 0, 256)];
            at = Int(244);
            for (int i = 0; i < Attachments.Length; i++, at += 92)
            {
                var local = Matrix4x4.identity;
                for (int row = 0; row < 3; row++) local.SetRow(row, Row(at + 12 + row * 16));
                Attachments[i] = new Attachment { Name = Text(at + Int(at)), Bone = Mathf.Clamp(Int(at + 8), 0, count - 1), Local = local };
            }
            Params = new PoseParam[Mathf.Clamp(Int(300), 0, 64)];
            at = Int(304);
            for (int i = 0; i < Params.Length; i++, at += 20)
                Params[i] = new PoseParam { Name = Text(at + Int(at)), Start = Single(at + 8), End = Single(at + 12), Loop = Single(at + 16) };
            blockCount = Int(352);
            blockTable = Int(356);
            if (blockCount > 1) blocks = read(SourceContent.Normalize(Text(Int(348))));
            for (int i = 0, group = Int(340); i < Mathf.Clamp(Int(336), 0, 32); i++, group += 8)
            {
                var bytes = read(SourceContent.Normalize(Text(group + Int(group + 4))));
                if (bytes == null || bytes.Length < 408 || BitConverter.ToInt32(bytes, 0) != 0x54534449) continue;
                var other = new SourceRigData(bytes, read);
                includes.Add((other, SequenceCount, Array.ConvertAll(other.Bones, bone =>
                    Array.FindIndex(Bones, mine => mine.Name.Equals(bone.Name, StringComparison.OrdinalIgnoreCase))),
                    Array.ConvertAll(other.Params, param => FindParam(param.Name))));
                SequenceCount += other.SequenceCount;
            }
        }

        internal int FindSequence(string name)
        {
            for (int i = 0; i < own; i++)
            {
                int at = sequences + i * 212;
                if (Text(at + Int(at + 4)).Equals(name, StringComparison.OrdinalIgnoreCase) ||
                    Text(at + Int(at + 8)).Equals(name, StringComparison.OrdinalIgnoreCase)) return i;
            }
            foreach (var include in includes)
                if (include.Data.FindSequence(name) is >= 0 and var found) return include.First + found;
            return -1;
        }

        internal string SequenceName(int index) => index >= own ? Owner(index, out int local).SequenceName(local) : Text(sequences + index * 212 + Int(sequences + index * 212 + 4));
        // mstudioevent_t. only the old numbered kind, cars don't use names.
        internal (float Cycle, int Id)[] Events(int index)
        {
            if (index >= own) return Owner(index, out int local).Events(local);
            int at = sequences + index * 212;
            var found = new (float, int)[Mathf.Clamp(Int(at + 24), 0, 64)];
            at += Int(at + 28);
            for (int i = 0; i < found.Length; i++, at += 80) found[i] = (Single(at), Int(at + 4));
            return found;
        }

        internal bool Loops(int index) => (Flags(index) & Looping) != 0;
        private int Flags(int index) => index >= own ? Owner(index, out int local).Flags(local) : Int(sequences + index * 212 + 12);

        private SourceRigData Owner(int index, out int local)
        {
            var include = includes.FindLast(item => index >= item.First);
            local = index - include.First;
            return include.Data;
        }
        internal int FindParam(string name) => Array.FindIndex(Params, param => param.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        // Studio_Duration: cycles per second is the blend weighted fps over frames minus one.
        internal float Duration(int index)
        {
            if (index >= own) return Owner(index, out int local).Duration(local);
            int at = Animation(index, 0, 0);
            if (at < 0) return 0f;
            float fps = Single(at + 8);
            return fps > 0f && Int(at + 16) > 1 ? (Int(at + 16) - 1) / fps : 0f;
        }

        private int Animation(int sequence, int x, int y)
        {
            int at = sequences + sequence * 212, width = Int(at + 68), height = Int(at + 72);
            int blend = at + Int(at + 60) + (Mathf.Min(y, height - 1) * width + Mathf.Min(x, width - 1)) * 2;
            if (blend < 0 || blend > mdl.Length - 2) return -1;
            int index = BitConverter.ToInt16(mdl, blend);
            return index >= 0 && index < animationCount ? animations + index * 100 : -1;
        }

        internal void Evaluate(int sequence, float cycle, float[] pose, Vector3[] positions, Quaternion[] rotations)
        {
            for (int i = 0; i < Bones.Length; i++) { positions[i] = Bones[i].Position; rotations[i] = Bones[i].Rotation; }
            if (sequence >= 0 && sequence < SequenceCount) Accumulate(sequence, cycle, pose, positions, rotations);
            for (int i = 0; i < SequenceCount; i++)
                if (i != sequence && (Flags(i) & AutoPlay) != 0) Accumulate(i, 0f, pose, positions, rotations);
        }

        private void Accumulate(int sequence, float cycle, float[] pose, Vector3[] positions, Quaternion[] rotations)
        {
            if (sequence >= own) { Borrow(sequence, cycle, pose, positions, rotations); return; }
            int at = sequences + sequence * 212, flags = Int(at + 12), count = Bones.Length;
            Blend(at, 0, pose, out int x, out float sx);
            Blend(at, 1, pose, out int y, out float sy);
            var p = new Vector3[count];
            var q = new Quaternion[count];
            if (!Sample(Animation(sequence, x, y), cycle, p, q)) return;
            if (sx > .001f) Mix(Animation(sequence, x + 1, y), cycle, sx, p, q);
            if (sy > .001f)
            {
                var p2 = new Vector3[count];
                var q2 = new Quaternion[count];
                if (Sample(Animation(sequence, x, y + 1), cycle, p2, q2))
                {
                    if (sx > .001f) Mix(Animation(sequence, x + 1, y + 1), cycle, sx, p2, q2);
                    for (int i = 0; i < count; i++) { p[i] = Vector3.Lerp(p[i], p2[i], sy); q[i] = Quaternion.Slerp(q[i], q2[i], sy); }
                }
            }
            int weights = Int(at + 156);
            for (int i = 0; i < count; i++)
            {
                float weight = weights > 0 ? Single(at + weights + i * 4) : 1f;
                if (weight <= 0f) continue;
                if ((flags & Delta) == 0)
                {
                    positions[i] = Vector3.Lerp(positions[i], p[i], weight);
                    rotations[i] = Quaternion.Slerp(rotations[i], q[i], weight);
                    continue;
                }
                var turn = Quaternion.Slerp(Quaternion.identity, q[i], weight);
                rotations[i] = (flags & Post) != 0 ? rotations[i] * turn : turn * rotations[i];
                positions[i] += p[i] * weight;
            }
        }

        private void Borrow(int sequence, float cycle, float[] pose, Vector3[] positions, Quaternion[] rotations)
        {
            var include = includes.FindLast(item => sequence >= item.First);
            var data = include.Data;
            var p = new Vector3[data.Bones.Length];
            var q = new Quaternion[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                int mine = include.Bones[i];
                p[i] = mine >= 0 ? positions[mine] : data.Bones[i].Position;
                q[i] = mine >= 0 ? rotations[mine] : data.Bones[i].Rotation;
            }
            data.Accumulate(sequence - include.First, cycle, Array.ConvertAll(include.Params, index => index >= 0 && index < pose.Length ? pose[index] : 0f), p, q);
            for (int i = 0; i < p.Length; i++)
            {
                int mine = include.Bones[i];
                if (mine < 0) continue;
                positions[mine] = p[i];
                rotations[mine] = q[i];
            }
        }

        private void Mix(int animation, float cycle, float amount, Vector3[] p, Quaternion[] q)
        {
            var p2 = new Vector3[p.Length];
            var q2 = new Quaternion[q.Length];
            if (!Sample(animation, cycle, p2, q2)) return;
            for (int i = 0; i < p.Length; i++) { p[i] = Vector3.Lerp(p[i], p2[i], amount); q[i] = Quaternion.Slerp(q[i], q2[i], amount); }
        }

        // Studio_LocalPoseParameter
        private void Blend(int at, int axis, float[] pose, out int index, out float setting)
        {
            index = 0;
            setting = 0f;
            int param = Int(at + 76 + axis * 4), size = Int(at + 68 + axis * 4);
            if (param < 0 || param >= Params.Length || size < 2) return;
            float value = pose[param];
            int keys = Int(at + 160);
            if (keys == 0)
            {
                float start = Single(at + 84 + axis * 4), end = Single(at + 92 + axis * 4);
                setting = start == end ? 0f : Mathf.Clamp01((value - start) / (end - start)) * (size - 1);
                index = Mathf.Min((int)setting, size - 2);
                setting -= index;
                return;
            }
            int row = at + keys + axis * Int(at + 68) * 4;
            for (; ; index++)
            {
                float low = Single(row + index * 4), high = Single(row + index * 4 + 4);
                setting = high == low ? 0f : (value - low) / (high - low);
                if (index >= size - 2 || setting <= 1f) break;
            }
            setting = Mathf.Clamp01(setting);
        }

        private bool Sample(int anim, float cycle, Vector3[] positions, Quaternion[] rotations)
        {
            if (anim < 0) return false;
            bool delta = (Int(anim + 12) & Delta) != 0;
            for (int i = 0; i < Bones.Length; i++)
            {
                positions[i] = delta ? Vector3.zero : Bones[i].Position;
                rotations[i] = delta ? Quaternion.identity : Bones[i].Rotation;
            }
            int frames = Int(anim + 16);
            float at = Mathf.Clamp01(cycle) * Mathf.Max(0, frames - 1);
            int frame = (int)at;
            float blend = at - frame;
            int block = Int(anim + 52), index = Int(anim + 56), section = Int(anim + 84);
            if (section != 0)
            {
                int slot;
                if (frames > section && frame == frames - 1) { frame = 0; slot = frames / section + 1; }
                else { slot = frame / section; frame -= slot * section; }
                int entry = anim + Int(anim + 80) + slot * 8;
                block = Int(entry);
                index = Int(entry + 4);
            }
            byte[] data = mdl;
            int cursor = anim + index;
            if (block != 0)
            {
                if (blocks == null || block < 0 || block >= blockCount) return false;
                data = blocks;
                cursor = Int(blockTable + block * 8) + index;
            }
            else if (index == 0) return true;
            while (cursor >= 0 && cursor <= data.Length - 4)
            {
                int bone = data[cursor], flags = data[cursor + 1], next = BitConverter.ToInt16(data, cursor + 2), body = cursor + 4;
                if (bone == 255 || bone >= Bones.Length) break;
                var info = Bones[bone];
                int after = body;
                if ((flags & 2) != 0) { rotations[bone] = SourcePropModels.ReadRotation(data, body, 6); after += 6; }
                if ((flags & 32) != 0) { rotations[bone] = SourcePropModels.ReadRotation(data, body, 8); after += 8; }
                if ((flags & 8) != 0)
                {
                    Values(data, body, frame, info.EulerScale, out var a, out var b);
                    if ((flags & 16) == 0) { a += info.Euler; b += info.Euler; }
                    rotations[bone] = blend > .001f && a != b ? Quaternion.Slerp(FromEuler(a), FromEuler(b), blend) : FromEuler(a);
                    after += 6;
                }
                if ((flags & 1) != 0)
                    positions[bone] = new Vector3(Mathf.HalfToFloat(BitConverter.ToUInt16(data, after)),
                        Mathf.HalfToFloat(BitConverter.ToUInt16(data, after + 2)), Mathf.HalfToFloat(BitConverter.ToUInt16(data, after + 4)));
                else if ((flags & 4) != 0)
                {
                    Values(data, after, frame, info.PositionScale, out var a, out var b);
                    positions[bone] = Vector3.Lerp(a, b, blend) + ((flags & 16) == 0 ? info.Position : Vector3.zero);
                }
                if (next == 0) break;
                cursor += next;
            }
            return true;
        }

        private static void Values(byte[] data, int at, int frame, Vector3 scale, out Vector3 now, out Vector3 then)
        {
            now = then = Vector3.zero;
            for (int axis = 0; axis < 3; axis++)
            {
                int offset = BitConverter.ToInt16(data, at + axis * 2);
                if (offset <= 0) continue;
                Value(data, at + offset, frame, out int a, out int b);
                now[axis] = a * scale[axis];
                then[axis] = b * scale[axis];
            }
        }

        // ExtractAnimValue. valid and total bytes, then that many shorts, over and over.
        private static void Value(byte[] data, int at, int k, out int now, out int then)
        {
            now = then = 0;
            int valid = data[at], total = data[at + 1];
            if (valid == 1 && total == 1) { now = then = BitConverter.ToInt16(data, at + 2); return; }
            while (total <= k)
            {
                k -= total;
                at += (valid + 1) * 2;
                valid = data[at];
                total = data[at + 1];
                if (total == 0) return;
            }
            now = BitConverter.ToInt16(data, at + (Mathf.Min(k, valid - 1) + 1) * 2);
            if (valid > k + 1) then = BitConverter.ToInt16(data, at + (k + 2) * 2);
            else then = total > k + 1 || at + (valid + 3) * 2 > data.Length ? now : BitConverter.ToInt16(data, at + (valid + 2) * 2);
        }

        internal static Quaternion FromEuler(Vector3 angles)
        {
            float sy = Mathf.Sin(angles.z * .5f), cy = Mathf.Cos(angles.z * .5f), sp = Mathf.Sin(angles.y * .5f),
                cp = Mathf.Cos(angles.y * .5f), sr = Mathf.Sin(angles.x * .5f), cr = Mathf.Cos(angles.x * .5f);
            return new Quaternion(sr * cp * cy - cr * sp * sy, cr * sp * cy + sr * cp * sy, cr * cp * sy - sr * sp * cy, cr * cp * cy + sr * sp * sy);
        }

        // swapping y and z mirrors the space, so turns run backwards too.
        internal static Quaternion Turn(Quaternion q) => new(-q.x, -q.z, -q.y, q.w);

        internal static Matrix4x4 Convert(Matrix4x4 m)
        {
            var result = Matrix4x4.identity;
            int[] swap = { 0, 2, 1 };
            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 3; column++) result[row, column] = m[swap[row], swap[column]];
                result[row, 3] = m[swap[row], 3] * SourceBsp.Units;
            }
            return result;
        }

        private int Int(int offset) => BitConverter.ToInt32(mdl, offset);
        private float Single(int offset) => BitConverter.ToSingle(mdl, offset);
        private Vector3 Vec(int offset) => new(Single(offset), Single(offset + 4), Single(offset + 8));
        private Vector4 Row(int offset) => new(Single(offset), Single(offset + 4), Single(offset + 8), Single(offset + 12));
        private string Text(int offset) => SourceBsp.NameAt(mdl, offset);
    }

    // the moving version of a map prop. bones and attachments are real transforms, so things can hang off them.
    internal sealed class SourceRig : MonoBehaviour
    {
        internal SourceRigData Data;
        internal string Model;
        internal Transform[] Bones;
        internal Transform[] Attachments;
        internal event Action<string> Finished;
        internal event Action<int> Cue;
        private (float Cycle, int Id)[] cues = Array.Empty<(float, int)>();
        private float[] pose;
        private Vector3[] positions;
        private Quaternion[] rotations;
        private int sequence;
        private float cycle, rate = 1f, duration;
        private bool playing, dirty = true;

        internal string Sequence => Data.SequenceCount > 0 && sequence >= 0 ? Data.SequenceName(sequence) : "";
        internal float Cycle => cycle;
        internal bool Playing => playing;

        internal void Bind(SourceRigData data, string model)
        {
            Data = data;
            Model = model;
            pose = new float[data.Params.Length];
            for (int i = 0; i < pose.Length; i++) pose[i] = Mathf.Clamp(0f, Mathf.Min(data.Params[i].Start, data.Params[i].End), Mathf.Max(data.Params[i].Start, data.Params[i].End));
            positions = new Vector3[data.Bones.Length];
            rotations = new Quaternion[data.Bones.Length];
            Bones = new Transform[data.Bones.Length];
            for (int i = 0; i < Bones.Length; i++)
            {
                Bones[i] = new GameObject(data.Bones[i].Name).transform;
                Bones[i].SetParent(data.Bones[i].Parent >= 0 ? Bones[data.Bones[i].Parent] : transform, false);
            }
            Attachments = new Transform[data.Attachments.Length];
            for (int i = 0; i < Attachments.Length; i++)
            {
                var info = data.Attachments[i];
                var local = SourceRigData.Convert(info.Local);
                Attachments[i] = new GameObject(info.Name).transform;
                Attachments[i].SetParent(Bones[info.Bone], false);
                // our props look down their own right side, attachments do the same so parented things line up.
                Attachments[i].SetLocalPositionAndRotation(local.GetColumn(3), local.rotation);
            }
            Play(0);
            Pose();
        }

        internal Transform Attachment(string name)
        {
            int index = Array.FindIndex(Data.Attachments, item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            return index >= 0 ? Attachments[index] : null;
        }

        internal bool SetPose(string name, float value)
        {
            int index = Data.FindParam(name);
            if (index < 0) return false;
            var param = Data.Params[index];
            if (param.Loop > 0f)
            {
                float middle = (param.Start + param.End) * .5f;
                value = middle + Mathf.Repeat(value - middle + param.Loop * .5f, param.Loop) - param.Loop * .5f;
            }
            value = Mathf.Clamp(value, Mathf.Min(param.Start, param.End), Mathf.Max(param.Start, param.End));
            if (pose[index] == value) return true;
            pose[index] = value;
            dirty = true;
            return true;
        }

        internal float GetPose(string name)
        {
            int index = Data.FindParam(name);
            return index >= 0 ? pose[index] : 0f;
        }

        internal bool Play(string name, float speed = 1f)
        {
            int index = Data.FindSequence(name);
            if (index < 0) return false;
            rate = speed;
            Play(index);
            return true;
        }

        private void Play(int index)
        {
            if (index >= Data.SequenceCount) return;
            sequence = index;
            cycle = rate < 0f ? 1f : 0f;
            duration = Data.Duration(index);
            playing = duration > 0f;
            cues = Data.Events(index);
            dirty = true;
        }

        internal void Seek(float at)
        {
            cycle = Mathf.Clamp01(at);
            dirty = true;
        }

        private void Update()
        {
            string finished = null;
            float was = cycle;
            var ringing = cues;
            int now = sequence;
            if (playing)
            {
                cycle += Time.deltaTime * rate / duration;
                dirty = true;
                if (cycle is >= 1f or < 0f)
                {
                    if (Data.Loops(sequence)) cycle = Mathf.Repeat(cycle, 1f);
                    else
                    {
                        cycle = Mathf.Clamp01(cycle);
                        playing = false;
                        finished = Sequence;
                    }
                }
            }
            if (dirty) Pose();
            if (rate > 0f && Cue != null && was != cycle)
                foreach (var cue in ringing)
                    if (now == sequence && (cycle > was ? cue.Cycle >= was && cue.Cycle < cycle || finished != null && cue.Cycle >= was : cue.Cycle >= was || cue.Cycle < cycle)) Cue(cue.Id);
            if (finished != null) Finished?.Invoke(finished);
        }

        internal void Pose()
        {
            dirty = false;
            Data.Evaluate(sequence, cycle, pose, positions, rotations);
            for (int i = 0; i < Bones.Length; i++)
                Bones[i].SetLocalPositionAndRotation(SourceBsp.World(positions[i]), SourceRigData.Turn(rotations[i]));
        }
    }

    internal sealed partial class SourcePropModels
    {
        private readonly Dictionary<string, SourceRigData> rigs = new();

        internal SourceRigData RigData(string name)
        {
            name = SourceContent.Normalize(name);
            if (rigs.TryGetValue(name, out var data)) return data;
            try
            {
                var mdl = content.Read(name);
                if (mdl != null && Int(mdl, 0) == 0x54534449) data = new SourceRigData(mdl, content.Read);
            }
            catch (Exception error) when (error is ArgumentException or IndexOutOfRangeException)
            {
                Log.Warn($"[Source] {name} has a skeleton i can not read: {error.Message}");
            }
            rigs.Add(name, data);
            return data;
        }

        // idles with more than one frame or packed keys. the quick reader gives up on those and they'd sit in their bind pose.
        private Matrix4x4[] DecodeIdlePose(string name, byte[] mdl)
        {
            const int staticProp = 0x10;
            if ((Int(mdl, 152) & staticProp) != 0 || RigData(name) is not { SequenceCount: > 0 } data) return null;
            var values = new float[data.Params.Length];
            for (int i = 0; i < values.Length; i++)
                values[i] = Mathf.Clamp(0f, Mathf.Min(data.Params[i].Start, data.Params[i].End), Mathf.Max(data.Params[i].Start, data.Params[i].End));
            var positions = new Vector3[data.Bones.Length];
            var rotations = new Quaternion[data.Bones.Length];
            data.Evaluate(0, 0f, values, positions, rotations);
            var world = new Matrix4x4[data.Bones.Length];
            var skin = new Matrix4x4[data.Bones.Length];
            for (int i = 0; i < world.Length; i++)
            {
                var local = Matrix4x4.TRS(positions[i], rotations[i], Vector3.one);
                world[i] = data.Bones[i].Parent >= 0 ? world[data.Bones[i].Parent] * local : local;
                skin[i] = world[i] * data.Bones[i].InverseBind;
            }
            return skin;
        }

        // swaps the baked mesh for a skinned one. only the props that really move pay for it.
        internal SourceRig Rig(GameObject obj, string name, int skin)
        {
            if (!obj) return null;
            name = SourceContent.Normalize(name);
            if (obj.TryGetComponent<SourceRig>(out var rig) && rig.Model == name) return rig;
            var data = RigData(name);
            if (data == null) return null;
            bool sky = geometry.SkyRoot && obj.transform.IsChildOf(geometry.SkyRoot.transform);
            var weights = new List<BoneWeight>();
            (Mesh Mesh, Material[] Materials) model = default;
            try { model = Read(name, skin, sky, weights); }
            catch (Exception error) when (error is ArgumentException or IndexOutOfRangeException)
            {
                Log.Warn($"[Source] {name} could not grow bones: {error.Message}");
            }
            if (rig)
            {
                foreach (var bone in rig.Bones) if (bone && bone.parent == obj.transform) Object.DestroyImmediate(bone.gameObject);
                Object.DestroyImmediate(rig);
            }
            rig = obj.AddComponent<SourceRig>();
            rig.Bind(data, name);
            if (!model.Mesh) return rig;
            var binds = new Matrix4x4[data.Bones.Length];
            for (int i = 0; i < binds.Length; i++) binds[i] = SourceRigData.Convert(data.Bones[i].InverseBind);
            model.Mesh.boneWeights = weights.ToArray();
            model.Mesh.bindposes = binds;
            bool visible = true;
            if (obj.TryGetComponent<MeshRenderer>(out var old))
            {
                visible = old.enabled;
                Object.DestroyImmediate(old);
            }
            if (obj.TryGetComponent<MeshFilter>(out var filter)) Object.DestroyImmediate(filter);
            if (!obj.TryGetComponent<SkinnedMeshRenderer>(out var skinned)) skinned = obj.AddComponent<SkinnedMeshRenderer>();
            skinned.sharedMesh = model.Mesh;
            skinned.sharedMaterials = model.Materials;
            skinned.bones = rig.Bones;
            skinned.updateWhenOffscreen = true;
            skinned.enabled = visible;
            geometry.Ambient.Track(skinned, obj.transform.position, sky);
            if (sky) geometry.IncludeInSky(skinned);
            return rig;
        }

        private static BoneWeight Weights(byte[] vvd, int offset)
        {
            var weight = new BoneWeight();
            int count = Math.Min(3, (int)vvd[offset + 15]);
            float total = 0f;
            for (int i = 0; i < count; i++) total += Float(vvd, offset + 4 * i);
            if (count < 1 || total <= 0f) { weight.weight0 = 1f; return weight; }
            weight.boneIndex0 = vvd[offset + 12];
            weight.weight0 = Float(vvd, offset) / total;
            if (count > 1) { weight.boneIndex1 = vvd[offset + 13]; weight.weight1 = Float(vvd, offset + 4) / total; }
            if (count > 2) { weight.boneIndex2 = vvd[offset + 14]; weight.weight2 = Float(vvd, offset + 8) / total; }
            return weight;
        }
    }
}
