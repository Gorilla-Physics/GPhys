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
using System.Text;
using UnityEngine;

namespace GPhys.Types.Studio
{
    public sealed partial class StudioAnimLibrary
    {
        public const int Looping = 0x1, Snap = 0x2, Delta = 0x4, Autoplay = 0x8, Post = 0x10, AllZeros = 0x20,
            CyclePose = 0x80, Realtime = 0x100, Local = 0x200, Hidden = 0x400, Override = 0x800, World = 0x4000;
        public const int AlPost = 0x10, AlSpline = 0x40, AlXFade = 0x80, AlNoBlend = 0x200, AlLocal = 0x1000, AlPose = 0x4000;
        const int AnimRawPos = 1, AnimRawRot = 2, AnimAnimPos = 4, AnimAnimRot = 8, AnimDelta = 0x10, AnimRawRot2 = 0x20;
        public const int BoneFixedAlignment = 0x00100000;
        public const float HU = 0.019f;

        public sealed class Bone
        {
            public string name;
            public int parent, flags;
            public Vector3 pos, rot, posScale, rotScale;
            public Quaternion quat, qAlign;
            public Vector3 restPos;
            public Quaternion restRot;
        }

        public sealed class PoseParam
        {
            public string name;
            public float start, end, loop;
        }

        public struct Movement
        {
            public int endFrame, flags;
            public float v0, v1, angle;
            public Vector3 vector, position;
        }

        public struct IKRule
        {
            public int type, chain, bone, slot;
            public float height, radius, floor, start, peak, tail, end, contact, drop, top;
        }

        public sealed class ScaleSet
        {
            public Vector3[] posScale, rotScale;
        }

        public sealed class Anim
        {
            public string name;
            public float fps;
            public int flags, numFrames, sectionFrames, scaleSet = -1;
            public int[] sections;
            public Movement[] movements;
            public IKRule[] ikRules;
        }

        public struct Event
        {
            public float cycle;
            public int id, type;
            public string options, name;
        }

        public struct AutoLayer
        {
            public int sequence, pose, flags;
            public float start, peak, tail, end;
        }

        public sealed class Sequence
        {
            public int index;
            public string name, activity;
            public int actWeight, flags;
            public float fadeIn, fadeOut;
            public int groupX, groupY, param0, param1;
            public float paramStart0, paramStart1, paramEnd0, paramEnd1;
            public float[] poseKeys;
            public int[] anims;
            public float[] weights;
            public int nextSeq, cyclePose;
            public Event[] events;
            public AutoLayer[] autoLayers;
            public string keyValues;
            public Bounds bounds;
            public int Anim(int x, int y)
            {
                if (x >= groupX) x = groupX - 1;
                if (y >= groupY) y = groupY - 1;
                return anims[y * groupX + x];
            }
            public float PoseKey(int param, int anim) => poseKeys[param * groupX + anim];
        }

        public sealed class Attachment
        {
            public string name;
            public int bone;
            public Matrix4x4 local;
        }

        public Bone[] Bones;
        public PoseParam[] PoseParams;
        public Attachment[] Attachments;
        public (string name, int[] links)[] IKChains;
        public ScaleSet[] ScaleSets = Array.Empty<ScaleSet>();
        public Anim[] Anims;
        public Sequence[] Sequences;
        public byte[] Blob;
        readonly Dictionary<string, int> sequenceLookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, List<int>> activityLookup = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, int> boneLookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        static string Str(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
        static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static Quaternion Q(BinaryReader r) => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        public static Vector3 ToUnity(Vector3 v) => new Vector3(-v.y, v.z, v.x);
        public static Vector3 PosToUnity(Vector3 v) => new Vector3(-v.y * HU, v.z * HU, v.x * HU);
        public static Quaternion ToUnity(Quaternion q) => new Quaternion(q.y, -q.z, -q.x, q.w);
        public static float YawToUnity(float sourceDegrees) => -sourceDegrees;

        public StudioAnimLibrary(byte[] data)
        {
            using var r = new BinaryReader(new MemoryStream(data));
            int version = 0;
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "GSAL" || ((version = r.ReadInt32()) != 1 && version != 2))
                throw new InvalidDataException("not a GPhys studio animation library");
            Bones = new Bone[r.ReadInt32()];
            for (int i = 0; i < Bones.Length; i++)
            {
                var b = Bones[i] = new Bone { name = Str(r), parent = r.ReadInt32() };
                b.pos = V3(r); b.quat = Q(r); b.rot = V3(r); b.posScale = V3(r); b.rotScale = V3(r); b.qAlign = Q(r);
                b.flags = r.ReadInt32();
                b.restPos = PosToUnity(b.pos);
                b.restRot = ToUnity(b.quat);
                boneLookup[b.name] = i;
            }
            PoseParams = new PoseParam[r.ReadInt32()];
            for (int i = 0; i < PoseParams.Length; i++)
                PoseParams[i] = new PoseParam { name = Str(r), start = r.ReadSingle(), end = r.ReadSingle(), loop = r.ReadSingle() };
            Attachments = new Attachment[r.ReadInt32()];
            for (int i = 0; i < Attachments.Length; i++)
            {
                var a = Attachments[i] = new Attachment { name = Str(r), bone = r.ReadInt32() };
                var m = new float[12];
                for (int k = 0; k < 12; k++) m[k] = r.ReadSingle();
                a.local = SourceMatrix(m);
            }
            IKChains = new (string, int[])[r.ReadInt32()];
            for (int i = 0; i < IKChains.Length; i++)
            {
                string name = Str(r);
                var links = new int[r.ReadInt32()];
                for (int k = 0; k < links.Length; k++) links[k] = r.ReadInt32();
                IKChains[i] = (name, links);
            }
            if (version >= 2)
            {
                ScaleSets = new ScaleSet[r.ReadInt32()];
                for (int s = 0; s < ScaleSets.Length; s++)
                {
                    var set = ScaleSets[s] = new ScaleSet { posScale = new Vector3[Bones.Length], rotScale = new Vector3[Bones.Length] };
                    for (int i = 0; i < Bones.Length; i++)
                    {
                        set.posScale[i] = V3(r);
                        set.rotScale[i] = V3(r);
                    }
                }
            }
            Anims = new Anim[r.ReadInt32()];
            for (int i = 0; i < Anims.Length; i++)
            {
                var a = Anims[i] = new Anim { name = Str(r), fps = r.ReadSingle(), flags = r.ReadInt32(), numFrames = r.ReadInt32(), sectionFrames = r.ReadInt32() };
                if (version >= 2) a.scaleSet = r.ReadInt32();
                a.sections = new int[r.ReadInt32()];
                for (int k = 0; k < a.sections.Length; k++) a.sections[k] = r.ReadInt32();
                a.movements = new Movement[r.ReadInt32()];
                for (int k = 0; k < a.movements.Length; k++)
                    a.movements[k] = new Movement { endFrame = r.ReadInt32(), flags = r.ReadInt32(), v0 = r.ReadSingle(), v1 = r.ReadSingle(),
                        angle = r.ReadSingle(), vector = V3(r), position = V3(r) };
                a.ikRules = new IKRule[r.ReadInt32()];
                for (int k = 0; k < a.ikRules.Length; k++)
                    a.ikRules[k] = new IKRule { type = r.ReadInt32(), chain = r.ReadInt32(), bone = r.ReadInt32(), slot = r.ReadInt32(),
                        height = r.ReadSingle(), radius = r.ReadSingle(), floor = r.ReadSingle(), start = r.ReadSingle(), peak = r.ReadSingle(),
                        tail = r.ReadSingle(), end = r.ReadSingle(), contact = r.ReadSingle(), drop = r.ReadSingle(), top = r.ReadSingle() };
            }
            Sequences = new Sequence[r.ReadInt32()];
            for (int i = 0; i < Sequences.Length; i++)
            {
                var s = Sequences[i] = new Sequence { index = i, name = Str(r), activity = Str(r), actWeight = r.ReadInt32(), flags = r.ReadInt32(),
                    fadeIn = r.ReadSingle(), fadeOut = r.ReadSingle() };
                s.groupX = r.ReadInt32(); s.groupY = r.ReadInt32(); s.param0 = r.ReadInt32(); s.param1 = r.ReadInt32();
                s.paramStart0 = r.ReadSingle(); s.paramStart1 = r.ReadSingle(); s.paramEnd0 = r.ReadSingle(); s.paramEnd1 = r.ReadSingle();
                if (r.ReadInt32() != 0)
                {
                    int stored = 2 * s.groupX;
                    if (s.groupY > s.groupX + 1) throw new InvalidDataException("Incomplete pose keys for " + s.name);
                    s.poseKeys = new float[Math.Max(stored, s.groupX + s.groupY)];
                    for (int k = 0; k < stored; k++) s.poseKeys[k] = r.ReadSingle();
                    if (s.groupY > s.groupX) s.poseKeys[stored] = s.paramEnd1;
                }
                s.anims = new int[s.groupX * s.groupY];
                for (int k = 0; k < s.anims.Length; k++) s.anims[k] = r.ReadInt32();
                s.weights = new float[Bones.Length];
                for (int k = 0; k < s.weights.Length; k++) s.weights[k] = r.ReadSingle();
                s.nextSeq = r.ReadInt32();
                s.events = new Event[r.ReadInt32()];
                for (int k = 0; k < s.events.Length; k++)
                    s.events[k] = new Event { cycle = r.ReadSingle(), id = r.ReadInt32(), type = r.ReadInt32(), options = Str(r), name = Str(r) };
                s.autoLayers = new AutoLayer[r.ReadInt32()];
                for (int k = 0; k < s.autoLayers.Length; k++)
                    s.autoLayers[k] = new AutoLayer { sequence = r.ReadInt32(), pose = r.ReadInt32(), flags = r.ReadInt32(),
                        start = r.ReadSingle(), peak = r.ReadSingle(), tail = r.ReadSingle(), end = r.ReadSingle() };
                s.keyValues = Str(r);
                int locks = r.ReadInt32();
                r.BaseStream.Seek(locks * 16, SeekOrigin.Current);
                s.cyclePose = r.ReadInt32();
                Vector3 min = PosToUnity(V3(r)), max = PosToUnity(V3(r));
                s.bounds = new Bounds((min + max) * .5f, new Vector3(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y), Mathf.Abs(max.z - min.z)));
                if (!sequenceLookup.TryGetValue(s.name, out int prior) || (Sequences[prior].flags & Override) != 0)
                    sequenceLookup[s.name] = i;
            }
            foreach (var s in Sequences)
            {
                for (int k = 0; k < s.autoLayers.Length; k++)
                {
                    int target = s.autoLayers[k].sequence;
                    if ((uint)target < Sequences.Length && (Sequences[target].flags & Override) != 0)
                        s.autoLayers[k].sequence = sequenceLookup[Sequences[target].name];
                }
                if (s.activity.Length == 0 || (s.flags & Override) != 0) continue;
                int first = sequenceLookup[s.name];
                if (first != s.index && string.Equals(Sequences[first].activity, s.activity, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!activityLookup.TryGetValue(s.activity, out var list)) activityLookup[s.activity] = list = new List<int>();
                list.Add(s.index);
            }
            Blob = r.ReadBytes(r.ReadInt32());
        }

        internal static Matrix4x4 SourceMatrix(float[] m)
        {
            var c = new Matrix4x4();
            c.SetColumn(0, new Vector4(0, 0, 1, 0)); c.SetColumn(1, new Vector4(-1, 0, 0, 0)); c.SetColumn(2, new Vector4(0, 1, 0, 0)); c.SetColumn(3, new Vector4(0, 0, 0, 1));
            var s = Matrix4x4.identity;
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 4; col++) s[row, col] = m[row * 4 + col];
            var result = c * s * c.transpose;
            result.SetColumn(3, new Vector4(result.m03 * HU, result.m13 * HU, result.m23 * HU, 1));
            return result;
        }

        public int LookupSequence(string name) => name != null && sequenceLookup.TryGetValue(name, out int i) ? i : -1;
        public int LookupBone(string name) => name != null && boneLookup.TryGetValue(name, out int i) ? i : -1;
        public int LookupPoseParameter(string name)
        {
            for (int i = 0; i < PoseParams.Length; i++)
                if (string.Equals(PoseParams[i].name, name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
        public int LookupAttachment(string name)
        {
            for (int i = 0; i < Attachments.Length; i++)
                if (string.Equals(Attachments[i].name, name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
        public bool HasActivity(string activity) => activity != null && activityLookup.ContainsKey(activity);

        public int SelectWeightedSequence(string activity, int current = -1, System.Random random = null)
        {
            if (activity == null || !activityLookup.TryGetValue(activity, out var list)) return -1;
            if (current >= 0 && list.Contains(current) && list.Count == 1) return current;
            int total = 0;
            foreach (int s in list) total += Math.Max(1, Math.Abs(Sequences[s].actWeight));
            int pick = random != null ? random.Next(total) : UnityEngine.Random.Range(0, total);
            foreach (int s in list)
            {
                pick -= Math.Max(1, Math.Abs(Sequences[s].actWeight));
                if (pick < 0) return s;
            }
            return list[0];
        }

        public IEnumerable<string> Activities => activityLookup.Keys;


        public float PoseToControl(int index, float value)
        {
            var p = PoseParams[index];
            if (p.loop != 0)
            {
                float wrap = (p.start + p.end) / 2 + p.loop / 2;
                float shift = p.loop - wrap;
                value -= p.loop * Mathf.Floor((value + shift) / p.loop);
            }
            float ctl = (value - p.start) / (p.end - p.start);
            return Mathf.Clamp01(ctl);
        }

        public float ControlToPose(int index, float ctl)
        {
            var p = PoseParams[index];
            return ctl * (p.end - p.start) + p.start;
        }

        public void LocalPoseParameter(float[] poses, Sequence s, int local, out float setting, out int index)
        {
            int pose = local == 0 ? s.param0 : s.param1;
            int group = local == 0 ? s.groupX : s.groupY;
            if (pose < 0 || group <= 1)
            {
                setting = 0; index = 0;
                return;
            }
            var p = PoseParams[pose];
            float value = poses[pose];
            if (p.loop != 0)
            {
                float wrap = (p.start + p.end) / 2f + p.loop / 2f;
                float shift = p.loop - wrap;
                value -= p.loop * Mathf.Floor((value + shift) / p.loop);
            }
            if (s.poseKeys == null)
            {
                float localStart = ((local == 0 ? s.paramStart0 : s.paramStart1) - p.start) / (p.end - p.start);
                float localEnd = ((local == 0 ? s.paramEnd0 : s.paramEnd1) - p.start) / (p.end - p.start);
                setting = Mathf.Clamp01((value - localStart) / (localEnd - localStart));
                index = 0;
                if (group > 2)
                {
                    index = (int)(setting * (group - 1));
                    if (index == group - 1) index = group - 2;
                    setting = setting * (group - 1) - index;
                }
            }
            else
            {
                value = value * (p.end - p.start) + p.start;
                index = 0;
                while (true)
                {
                    setting = (value - s.PoseKey(local, index)) / (s.PoseKey(local, index + 1) - s.PoseKey(local, index));
                    if (index < group - 2 && setting > 1) { index++; continue; }
                    break;
                }
                setting = Mathf.Clamp01(setting);
            }
        }

        public void SeqAnims(Sequence s, float[] poses, int[] anims, float[] weights)
        {
            LocalPoseParameter(poses, s, 0, out float s0, out int i0);
            LocalPoseParameter(poses, s, 1, out float s1, out int i1);
            anims[0] = s.Anim(i0, i1); weights[0] = (1 - s0) * (1 - s1);
            anims[1] = s.Anim(i0 + 1, i1); weights[1] = s0 * (1 - s1);
            anims[2] = s.Anim(i0, i1 + 1); weights[2] = (1 - s0) * s1;
            anims[3] = s.Anim(i0 + 1, i1 + 1); weights[3] = s0 * s1;
        }

        [ThreadStatic] static int[] seqAnims;
        [ThreadStatic] static float[] seqWeights;

        public float CyclesPerSecond(Sequence s, float[] poses)
        {
            seqAnims ??= new int[4]; seqWeights ??= new float[4];
            SeqAnims(s, poses, seqAnims, seqWeights);
            float t = 0;
            for (int i = 0; i < 4; i++)
            {
                var a = Anims[seqAnims[i]];
                if (seqWeights[i] > 0 && a.numFrames > 1) t += a.fps / (a.numFrames - 1) * seqWeights[i];
            }
            return t;
        }

        public float Duration(Sequence s, float[] poses)
        {
            float cps = CyclesPerSecond(s, poses);
            return cps == 0 ? 0 : 1 / cps;
        }

        static bool AnimPosition(Anim a, float cycle, out Vector3 pos, out float yaw)
        {
            float prev = 0;
            pos = Vector3.zero; yaw = 0;
            if (a.movements.Length == 0) return false;
            int loops = 0;
            if (cycle > 1) loops = (int)cycle;
            else if (cycle < 0) loops = (int)cycle - 1;
            cycle -= loops;
            float frame = cycle * (a.numFrames - 1);
            for (int i = 0; i < a.movements.Length; i++)
            {
                var m = a.movements[i];
                if (m.endFrame >= frame)
                {
                    float f = (frame - prev) / (m.endFrame - prev);
                    float d = m.v0 * f + .5f * (m.v1 - m.v0) * f * f;
                    pos += d * m.vector;
                    yaw = yaw * (1 - f) + m.angle * f;
                    if (loops != 0)
                    {
                        var last = a.movements[a.movements.Length - 1];
                        pos += loops * last.position;
                        yaw += loops * last.angle;
                    }
                    return true;
                }
                prev = m.endFrame;
                pos = m.position;
                yaw = m.angle;
            }
            return false;
        }

        public bool SeqMovement(Sequence s, float from, float to, float[] poses, out Vector3 delta, out float deltaYaw)
        {
            seqAnims ??= new int[4]; seqWeights ??= new float[4];
            SeqAnims(s, poses, seqAnims, seqWeights);
            Vector3 d = Vector3.zero; float yaw = 0; bool found = false;
            for (int i = 0; i < 4; i++)
            {
                if (seqWeights[i] == 0) continue;
                var a = Anims[seqAnims[i]];
                if (!AnimPosition(a, from, out var p0, out float y0) || !AnimPosition(a, to, out var p1, out float y1)) continue;
                Vector3 tmp = p1 - p0;
                float rad = -y0 * Mathf.Deg2Rad;
                tmp = new Vector3(tmp.x * Mathf.Cos(rad) - tmp.y * Mathf.Sin(rad), tmp.x * Mathf.Sin(rad) + tmp.y * Mathf.Cos(rad), tmp.z);
                d += tmp * seqWeights[i];
                yaw += (y1 - y0) * seqWeights[i];
                found = true;
            }
            delta = PosToUnity(d);
            deltaYaw = YawToUnity(yaw);
            return found;
        }

        public float GroundSpeed(Sequence s, float[] poses)
        {
            float t = Duration(s, poses);
            if (t <= 0 || !SeqMovement(s, 0, 1, poses, out var delta, out _)) return 0;
            return new Vector2(delta.x, delta.z).magnitude / t;
        }


        int AnimOffset(Anim a, ref int frame)
        {
            int section = 0;
            if (a.sectionFrames != 0)
            {
                if (a.numFrames > a.sectionFrames && frame == a.numFrames - 1)
                {
                    frame = 0;
                    section = a.numFrames / a.sectionFrames + 1;
                }
                else
                {
                    section = frame / a.sectionFrames;
                    frame -= section * a.sectionFrames;
                }
            }
            return section < a.sections.Length ? a.sections[section] : -1;
        }

        short S16(int o) => (short)(Blob[o] | Blob[o + 1] << 8);

        void Extract(int frame, int p, float scale, out float v1, out float v2)
        {
            if (p < 0) { v1 = v2 = 0; return; }
            int valid = Blob[p], total = Blob[p + 1];
            if (total == 1 && valid == 1) { v1 = v2 = S16(p + 2) * scale; return; }
            int k = frame;
            while (total <= k)
            {
                k -= total;
                p += 2 * (valid + 1);
                valid = Blob[p]; total = Blob[p + 1];
                if (total == 0) { v1 = v2 = 0; return; }
            }
            if (valid > k)
            {
                v1 = S16(p + 2 * (k + 1)) * scale;
                if (valid > k + 1) v2 = S16(p + 2 * (k + 2)) * scale;
                else v2 = total > k + 1 ? v1 : S16(p + 2 * (valid + 2)) * scale;
            }
            else
            {
                v1 = S16(p + 2 * valid) * scale;
                v2 = total > k + 1 ? v1 : S16(p + 2 * (valid + 2)) * scale;
            }
        }

        void Extract(int frame, int p, float scale, out float v1)
        {
            if (p < 0) { v1 = 0; return; }
            int valid = Blob[p], total = Blob[p + 1];
            int k = frame;
            while (total <= k)
            {
                k -= total;
                p += 2 * (valid + 1);
                valid = Blob[p]; total = Blob[p + 1];
                if (total == 0) { v1 = 0; return; }
            }
            v1 = valid > k ? S16(p + 2 * (k + 1)) * scale : S16(p + 2 * valid) * scale;
        }

        static Quaternion AngleQuaternion(float x, float y, float z)
        {
            float sy = Mathf.Sin(z * .5f), cy = Mathf.Cos(z * .5f);
            float sp = Mathf.Sin(y * .5f), cp = Mathf.Cos(y * .5f);
            float sr = Mathf.Sin(x * .5f), cr = Mathf.Cos(x * .5f);
            float srXcp = sr * cp, crXsp = cr * sp, crXcp = cr * cp, srXsp = sr * sp;
            return new Quaternion(srXcp * cy - crXsp * sy, crXsp * cy + srXcp * sy, crXcp * sy - srXsp * cy, crXcp * cy + srXsp * sy);
        }

        int Ptr(int valuePtr, int axis)
        {
            short off = S16(valuePtr + 2 * axis);
            return off > 0 ? valuePtr + off : -1;
        }

        Quaternion DecodeQuat(int o, int flags, int frame, float s, Bone b, Vector3 rotScale)
        {
            int data = o + 4;
            if ((flags & AnimRawRot) != 0)
            {
                int x = Blob[data] | Blob[data + 1] << 8, y = Blob[data + 2] | Blob[data + 3] << 8, zw = Blob[data + 4] | Blob[data + 5] << 8;
                float qx = (x - 32768) / 32768f, qy = (y - 32768) / 32768f, qz = ((zw & 0x7fff) - 16384) / 16384f;
                float qw = Mathf.Sqrt(Mathf.Max(0, 1 - qx * qx - qy * qy - qz * qz));
                return new Quaternion(qx, qy, qz, (zw >> 15) != 0 ? -qw : qw);
            }
            if ((flags & AnimRawRot2) != 0)
            {
                ulong v = BitConverter.ToUInt64(Blob, data);
                float qx = ((int)(v & 0x1fffff) - 1048576) * (1 / 1048576.5f);
                float qy = ((int)((v >> 21) & 0x1fffff) - 1048576) * (1 / 1048576.5f);
                float qz = ((int)((v >> 42) & 0x1fffff) - 1048576) * (1 / 1048576.5f);
                float qw = Mathf.Sqrt(Mathf.Max(0, 1 - qx * qx - qy * qy - qz * qz));
                return new Quaternion(qx, qy, qz, (v >> 63) != 0 ? -qw : qw);
            }
            bool delta = (flags & AnimDelta) != 0;
            if ((flags & AnimAnimRot) == 0) return delta ? Quaternion.identity : b.quat;
            Quaternion q;
            Vector3 baseRot = delta ? Vector3.zero : b.rot;
            if (s > .001f)
            {
                Extract(frame, Ptr(data, 0), rotScale.x, out float ax1, out float ax2);
                Extract(frame, Ptr(data, 1), rotScale.y, out float ay1, out float ay2);
                Extract(frame, Ptr(data, 2), rotScale.z, out float az1, out float az2);
                ax1 += baseRot.x; ay1 += baseRot.y; az1 += baseRot.z;
                ax2 += baseRot.x; ay2 += baseRot.y; az2 += baseRot.z;
                q = ax1 != ax2 || ay1 != ay2 || az1 != az2
                    ? StudioMath.Blend(AngleQuaternion(ax1, ay1, az1), AngleQuaternion(ax2, ay2, az2), s)
                    : AngleQuaternion(ax1, ay1, az1);
            }
            else
            {
                Extract(frame, Ptr(data, 0), rotScale.x, out float ax);
                Extract(frame, Ptr(data, 1), rotScale.y, out float ay);
                Extract(frame, Ptr(data, 2), rotScale.z, out float az);
                q = AngleQuaternion(ax + baseRot.x, ay + baseRot.y, az + baseRot.z);
            }
            if (!delta && (b.flags & BoneFixedAlignment) != 0) q = StudioMath.Align(b.qAlign, q);
            return q;
        }

        Vector3 DecodePos(int o, int flags, int frame, float s, Bone b, Vector3 posScale)
        {
            int data = o + 4;
            if ((flags & AnimRawPos) != 0)
            {
                int off = data + ((flags & AnimRawRot) != 0 ? 6 : 0) + ((flags & AnimRawRot2) != 0 ? 8 : 0);
                return new Vector3(Half(off), Half(off + 2), Half(off + 4));
            }
            bool delta = (flags & AnimDelta) != 0;
            if ((flags & AnimAnimPos) == 0) return delta ? Vector3.zero : b.pos;
            int vp = data + ((flags & AnimAnimRot) != 0 ? 6 : 0);
            Vector3 pos;
            if (s > .001f)
            {
                Extract(frame, Ptr(vp, 0), posScale.x, out float x1, out float x2);
                Extract(frame, Ptr(vp, 1), posScale.y, out float y1, out float y2);
                Extract(frame, Ptr(vp, 2), posScale.z, out float z1, out float z2);
                pos = new Vector3(x1 * (1 - s) + x2 * s, y1 * (1 - s) + y2 * s, z1 * (1 - s) + z2 * s);
            }
            else
            {
                Extract(frame, Ptr(vp, 0), posScale.x, out float x);
                Extract(frame, Ptr(vp, 1), posScale.y, out float y);
                Extract(frame, Ptr(vp, 2), posScale.z, out float z);
                pos = new Vector3(x, y, z);
            }
            return delta ? pos : pos + b.pos;
        }

        float Half(int o) => Mathf.HalfToFloat((ushort)(Blob[o] | Blob[o + 1] << 8));

        public void CalcAnimation(Vector3[] pos, Quaternion[] q, Sequence seq, int animIndex, float cycle)
        {
            var a = Anims[animIndex];
            float fFrame = cycle * (a.numFrames - 1);
            int frame = (int)fFrame;
            float s = fFrame - frame;
            int local = frame;
            int o = AnimOffset(a, ref local);
            bool delta = (a.flags & Delta) != 0;
            var scales = a.scaleSet >= 0 && a.scaleSet < ScaleSets.Length ? ScaleSets[a.scaleSet] : null;
            int next = o;
            for (int i = 0; i < Bones.Length; i++)
            {
                var b = Bones[i];
                bool animated = next >= 0 && Blob[next] == i;
                if (seq.weights[i] > 0)
                {
                    if (animated)
                    {
                        int flags = Blob[next + 1];
                        q[i] = ToUnity(DecodeQuat(next, flags, local, s, b, scales != null ? scales.rotScale[i] : b.rotScale));
                        pos[i] = PosToUnity(DecodePos(next, flags, local, s, b, scales != null ? scales.posScale[i] : b.posScale));
                    }
                    else if (delta)
                    {
                        q[i] = Quaternion.identity;
                        pos[i] = Vector3.zero;
                    }
                    else
                    {
                        q[i] = b.restRot;
                        pos[i] = b.restPos;
                    }
                }
                if (animated)
                {
                    short step = S16(next + 2);
                    next = step == 0 ? -1 : next + step;
                }
            }
        }
    }
}
