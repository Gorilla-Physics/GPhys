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

namespace GPhys.Types.Studio
{
    public static class StudioMath
    {
        public static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;

        public static Quaternion Align(Quaternion p, Quaternion q)
        {
            float a = 0, b = 0;
            for (int i = 0; i < 4; i++)
            {
                a += (p[i] - q[i]) * (p[i] - q[i]);
                b += (p[i] + q[i]) * (p[i] + q[i]);
            }
            return a > b ? new Quaternion(-q.x, -q.y, -q.z, -q.w) : q;
        }

        public static Quaternion Normalize(Quaternion q)
        {
            float l = Mathf.Sqrt(Dot(q, q));
            if (l <= 0) return q;
            float inv = 1 / l;
            return new Quaternion(q.x * inv, q.y * inv, q.z * inv, q.w * inv);
        }

        public static Quaternion Blend(Quaternion p, Quaternion q, float t)
        {
            q = Align(p, q);
            return BlendNoAlign(p, q, t);
        }

        public static Quaternion BlendNoAlign(Quaternion p, Quaternion q, float t)
        {
            float a = 1 - t;
            return Normalize(new Quaternion(a * p.x + t * q.x, a * p.y + t * q.y, a * p.z + t * q.z, a * p.w + t * q.w));
        }

        public static Quaternion Slerp(Quaternion p, Quaternion q, float t) => SlerpNoAlign(p, Align(p, q), t);

        public static Quaternion SlerpNoAlign(Quaternion p, Quaternion q, float t)
        {
            float cosom = Dot(p, q), sclp, sclq;
            if (1 + cosom > 1e-6f)
            {
                if (1 - cosom > 1e-6f)
                {
                    float omega = Mathf.Acos(cosom), sinom = Mathf.Sin(omega);
                    sclp = Mathf.Sin((1 - t) * omega) / sinom;
                    sclq = Mathf.Sin(t * omega) / sinom;
                }
                else { sclp = 1 - t; sclq = t; }
                return new Quaternion(sclp * p.x + sclq * q.x, sclp * p.y + sclq * q.y, sclp * p.z + sclq * q.z, sclp * p.w + sclq * q.w);
            }
            var qt = new Quaternion(-q.y, q.x, -q.w, q.z);
            sclp = Mathf.Sin((1 - t) * (.5f * Mathf.PI));
            sclq = Mathf.Sin(t * (.5f * Mathf.PI));
            return new Quaternion(sclp * p.x + sclq * qt.x, sclp * p.y + sclq * qt.y, sclp * p.z + sclq * qt.z, qt.w);
        }

        public static Quaternion Scale(Quaternion p, float t)
        {
            float sinom = Mathf.Min(Mathf.Sqrt(p.x * p.x + p.y * p.y + p.z * p.z), 1f);
            float sinsom = Mathf.Sin(Mathf.Asin(sinom) * t);
            t = sinsom / (sinom + float.Epsilon);
            float r = Mathf.Sqrt(Mathf.Max(0, 1 - sinsom * sinsom));
            return new Quaternion(p.x * t, p.y * t, p.z * t, p.w < 0 ? -r : r);
        }

        public static Quaternion Mult(Quaternion p, Quaternion q)
        {
            q = Align(p, q);
            return new Quaternion(
                p.x * q.w + p.y * q.z - p.z * q.y + p.w * q.x,
                -p.x * q.z + p.y * q.w + p.z * q.x + p.w * q.y,
                p.x * q.y - p.y * q.x + p.z * q.w + p.w * q.z,
                -p.x * q.x - p.y * q.y - p.z * q.z + p.w * q.w);
        }

        public static Quaternion SM(float s, Quaternion p, Quaternion q) => Normalize(Mult(Scale(p, s), q));
        public static Quaternion MA(Quaternion p, float s, Quaternion q) => Normalize(Mult(p, Scale(q, s)));

        public static Quaternion IdentityBlend(Quaternion p, float t)
        {
            float sclp = 1 - t;
            var q = new Quaternion(p.x * sclp, p.y * sclp, p.z * sclp, 0);
            q.w = p.w < 0 ? p.w * sclp - t : p.w * sclp + t;
            return Normalize(q);
        }

        public static float SimpleSpline(float value)
        {
            float sq = value * value;
            return 3 * sq - 2 * sq * value;
        }
    }

    public sealed class StudioPose
    {
        readonly StudioAnimLibrary lib;
        public float[] PoseParameters;
        readonly Stack<(Vector3[] pos, Quaternion[] q)> pool = new Stack<(Vector3[], Quaternion[])>();
        readonly int[] blendAnims = new int[3];
        readonly float[] blendWeights = new float[3];

        public StudioPose(StudioAnimLibrary library, float[] poseParameters)
        {
            lib = library;
            PoseParameters = poseParameters;
        }

        (Vector3[] pos, Quaternion[] q) Rent()
        {
            if (pool.Count > 0) return pool.Pop();
            return (new Vector3[lib.Bones.Length], new Quaternion[lib.Bones.Length]);
        }

        void Return((Vector3[] pos, Quaternion[] q) b) => pool.Push(b);

        public void InitPose(Vector3[] pos, Quaternion[] q)
        {
            for (int i = 0; i < lib.Bones.Length; i++)
            {
                pos[i] = lib.Bones[i].restPos;
                q[i] = lib.Bones[i].restRot;
            }
        }

        bool PoseIsAllZeros(StudioAnimLibrary.Sequence s, int i0, int i1) =>
            (lib.Anims[s.Anim(i0, i1)].flags & StudioAnimLibrary.AllZeros) != 0;

        void BlendBones(Quaternion[] q1, Vector3[] pos1, StudioAnimLibrary.Sequence s, Quaternion[] q2, Vector3[] pos2, float t)
        {
            if (t <= 0) return;
            if (t >= 1)
            {
                for (int i = 0; i < lib.Bones.Length; i++)
                    if (s.weights[i] > 0) { q1[i] = q2[i]; pos1[i] = pos2[i]; }
                return;
            }
            float s1 = 1 - t;
            for (int i = 0; i < lib.Bones.Length; i++)
            {
                if (s.weights[i] <= 0) continue;
                q1[i] = (lib.Bones[i].flags & StudioAnimLibrary.BoneFixedAlignment) != 0
                    ? StudioMath.BlendNoAlign(q2[i], q1[i], s1) : StudioMath.Blend(q2[i], q1[i], s1);
                pos1[i] = pos1[i] * s1 + pos2[i] * t;
            }
        }

        void ScaleBones(Quaternion[] q, Vector3[] pos, StudioAnimLibrary.Sequence s, float t)
        {
            float s1 = 1 - t;
            for (int i = 0; i < lib.Bones.Length; i++)
            {
                if (s.weights[i] <= 0) continue;
                q[i] = StudioMath.IdentityBlend(q[i], s1);
                pos[i] *= t;
            }
        }

        static void Calc3WayBlendIndices(int i0, int i1, float s0, float s1, StudioAnimLibrary.Sequence s, int[] anims, float[] w)
        {
            bool even = ((i0 + i1) & 1) == 0;
            int x1, y1, x2, y2, x3, y3;
            if (even)
            {
                if (s0 > s1) { x1 = 0; y1 = 0; x2 = 1; y2 = 0; x3 = 1; y3 = 1; w[0] = 1 - s0; w[1] = s0 - s1; }
                else { x1 = 1; y1 = 1; x2 = 0; y2 = 1; x3 = 0; y3 = 0; w[0] = s0; w[1] = s1 - s0; }
            }
            else
            {
                if (s0 + s1 > 1) { x1 = 1; y1 = 0; x2 = 1; y2 = 1; x3 = 0; y3 = 1; w[0] = 1 - s1; w[1] = s0 - 1 + s1; }
                else { x1 = 0; y1 = 1; x2 = 0; y2 = 0; x3 = 1; y3 = 0; w[0] = s1; w[1] = 1 - s0 - s1; }
            }
            anims[0] = s.Anim(i0 + x1, i1 + y1);
            anims[1] = s.Anim(i0 + x2, i1 + y2);
            anims[2] = s.Anim(i0 + x3, i1 + y3);
            if (w[1] < .001f) w[1] = 0;
            w[2] = 1 - w[0] - w[1];
        }

        public bool CalcPoseSingle(Vector3[] pos, Quaternion[] q, StudioAnimLibrary.Sequence s, float cycle, float time)
        {
            if (s == null || s.anims == null || s.anims.Length == 0 || s.groupX <= 0 || s.groupY <= 0) return false;
            lib.LocalPoseParameter(PoseParameters, s, 0, out float s0, out int i0);
            lib.LocalPoseParameter(PoseParameters, s, 1, out float s1, out int i1);
            if ((s.flags & StudioAnimLibrary.Realtime) != 0)
            {
                cycle = time * lib.CyclesPerSecond(s, PoseParameters);
                cycle -= (int)cycle;
            }
            else if ((s.flags & StudioAnimLibrary.CyclePose) != 0)
                cycle = s.cyclePose >= 0 ? PoseParameters[s.cyclePose] : 0;
            else if (cycle < 0 || cycle >= 1)
            {
                if ((s.flags & StudioAnimLibrary.Looping) != 0)
                {
                    cycle -= (int)cycle;
                    if (cycle < 0) cycle += 1;
                }
                else cycle = Mathf.Clamp01(cycle);
            }
            var b2 = Rent(); var b3 = Rent();
            bool result = true;
            try
            {
                if (s0 < .001f)
                {
                    if (s1 < .001f)
                    {
                        if (PoseIsAllZeros(s, i0, i1)) result = false;
                        else lib.CalcAnimation(pos, q, s, s.Anim(i0, i1), cycle);
                    }
                    else if (s1 > .999f) lib.CalcAnimation(pos, q, s, s.Anim(i0, i1 + 1), cycle);
                    else
                    {
                        lib.CalcAnimation(pos, q, s, s.Anim(i0, i1), cycle);
                        lib.CalcAnimation(b2.pos, b2.q, s, s.Anim(i0, i1 + 1), cycle);
                        BlendBones(q, pos, s, b2.q, b2.pos, s1);
                    }
                }
                else if (s0 > .999f)
                {
                    if (s1 < .001f)
                    {
                        if (PoseIsAllZeros(s, i0 + 1, i1)) result = false;
                        else lib.CalcAnimation(pos, q, s, s.Anim(i0 + 1, i1), cycle);
                    }
                    else if (s1 > .999f) lib.CalcAnimation(pos, q, s, s.Anim(i0 + 1, i1 + 1), cycle);
                    else
                    {
                        lib.CalcAnimation(pos, q, s, s.Anim(i0 + 1, i1), cycle);
                        lib.CalcAnimation(b2.pos, b2.q, s, s.Anim(i0 + 1, i1 + 1), cycle);
                        BlendBones(q, pos, s, b2.q, b2.pos, s1);
                    }
                }
                else if (s1 < .001f)
                {
                    if (PoseIsAllZeros(s, i0 + 1, i1))
                    {
                        lib.CalcAnimation(pos, q, s, s.Anim(i0, i1), cycle);
                        ScaleBones(q, pos, s, 1 - s0);
                    }
                    else if (PoseIsAllZeros(s, i0, i1))
                    {
                        lib.CalcAnimation(pos, q, s, s.Anim(i0 + 1, i1), cycle);
                        ScaleBones(q, pos, s, s0);
                    }
                    else
                    {
                        lib.CalcAnimation(pos, q, s, s.Anim(i0, i1), cycle);
                        lib.CalcAnimation(b2.pos, b2.q, s, s.Anim(i0 + 1, i1), cycle);
                        BlendBones(q, pos, s, b2.q, b2.pos, s0);
                    }
                }
                else if (s1 > .999f)
                {
                    lib.CalcAnimation(pos, q, s, s.Anim(i0, i1 + 1), cycle);
                    lib.CalcAnimation(b2.pos, b2.q, s, s.Anim(i0 + 1, i1 + 1), cycle);
                    BlendBones(q, pos, s, b2.q, b2.pos, s0);
                }
                else
                {
                    Calc3WayBlendIndices(i0, i1, s0, s1, s, blendAnims, blendWeights);
                    if (blendWeights[1] < .001f)
                    {
                        lib.CalcAnimation(pos, q, s, blendAnims[0], cycle);
                        lib.CalcAnimation(b2.pos, b2.q, s, blendAnims[2], cycle);
                        BlendBones(q, pos, s, b2.q, b2.pos, blendWeights[2] / (blendWeights[0] + blendWeights[2]));
                    }
                    else
                    {
                        lib.CalcAnimation(pos, q, s, blendAnims[0], cycle);
                        lib.CalcAnimation(b2.pos, b2.q, s, blendAnims[1], cycle);
                        BlendBones(q, pos, s, b2.q, b2.pos, blendWeights[1] / (blendWeights[0] + blendWeights[1]));
                        lib.CalcAnimation(b3.pos, b3.q, s, blendAnims[2], cycle);
                        BlendBones(q, pos, s, b3.q, b3.pos, blendWeights[2]);
                    }
                }
            }
            finally
            {
                Return(b3); Return(b2);
            }
            return result;
        }

        public void SlerpBones(Quaternion[] q1, Vector3[] pos1, StudioAnimLibrary.Sequence s, Quaternion[] q2, Vector3[] pos2, float t)
        {
            if (t <= 0) return;
            if (t > 1) t = 1;
            int n = lib.Bones.Length;
            if ((s.flags & StudioAnimLibrary.Delta) != 0)
            {
                bool post = (s.flags & StudioAnimLibrary.Post) != 0;
                for (int i = 0; i < n; i++)
                {
                    float s2 = t * s.weights[i];
                    if (s2 <= 0) continue;
                    q1[i] = post ? StudioMath.MA(q1[i], s2, q2[i]) : StudioMath.SM(s2, q2[i], q1[i]);
                    pos1[i] += pos2[i] * s2;
                }
                return;
            }
            for (int i = 0; i < n; i++)
            {
                float s2 = t * s.weights[i];
                if (s2 <= 0) continue;
                float s1 = 1 - s2;
                q1[i] = (lib.Bones[i].flags & StudioAnimLibrary.BoneFixedAlignment) != 0
                    ? StudioMath.SlerpNoAlign(q2[i], q1[i], s1) : StudioMath.Slerp(q2[i], q1[i], s1);
                pos1[i] = pos1[i] * s1 + pos2[i] * s2;
            }
        }

        public void AccumulatePose(Vector3[] pos, Quaternion[] q, int sequence, float cycle, float weight, float time, int depth = 0)
        {
            weight = Mathf.Clamp01(weight);
            if (sequence < 0 || sequence >= lib.Sequences.Length || depth > 8) return;
            var s = lib.Sequences[sequence];
            if (s.anims == null || s.anims.Length == 0 || s.groupX <= 0 || s.groupY <= 0) return;
            var b2 = Rent();
            try
            {
                if ((s.flags & StudioAnimLibrary.Local) != 0) InitPose(b2.pos, b2.q);
                if (CalcPoseSingle(b2.pos, b2.q, s, cycle, time))
                {
                    AddLocalLayers(b2.pos, b2.q, s, cycle, 1, time, depth);
                    SlerpBones(q, pos, s, b2.q, b2.pos, weight);
                }
            }
            finally { Return(b2); }
            AddSequenceLayers(pos, q, s, cycle, weight, time, depth);
        }

        float LayerRamp(StudioAnimLibrary.AutoLayer layer, float index, float weight, out bool skip)
        {
            skip = false;
            float s = 1;
            if (index < layer.start || index >= layer.end) { skip = true; return 0; }
            if (index < layer.peak && layer.start != layer.peak) s = (index - layer.start) / (layer.peak - layer.start);
            else if (index > layer.tail && layer.end != layer.tail) s = (layer.end - index) / (layer.end - layer.tail);
            if ((layer.flags & StudioAnimLibrary.AlSpline) != 0) s = StudioMath.SimpleSpline(s);
            if ((layer.flags & StudioAnimLibrary.AlXFade) != 0 && index > layer.tail) return s * weight / (1 - weight + s * weight);
            if ((layer.flags & StudioAnimLibrary.AlNoBlend) != 0) return s;
            return weight * s;
        }

        void AddSequenceLayers(Vector3[] pos, Quaternion[] q, StudioAnimLibrary.Sequence s, float cycle, float weight, float time, int depth)
        {
            foreach (var layer in s.autoLayers)
            {
                if ((layer.flags & StudioAnimLibrary.AlLocal) != 0) continue;
                float layerCycle = cycle, layerWeight = weight;
                if (layer.start != layer.end)
                {
                    float index;
                    if ((layer.flags & StudioAnimLibrary.AlPose) == 0) index = cycle;
                    else if (layer.pose >= 0)
                    {
                        var p = lib.PoseParams[layer.pose];
                        index = PoseParameters[layer.pose] * (p.end - p.start) + p.start;
                    }
                    else index = 0;
                    layerWeight = LayerRamp(layer, index, weight, out bool skip);
                    if (skip) continue;
                    if ((layer.flags & StudioAnimLibrary.AlPose) == 0) layerCycle = (cycle - layer.start) / (layer.end - layer.start);
                }
                AccumulatePose(pos, q, layer.sequence, layerCycle, layerWeight, time, depth + 1);
            }
        }

        void AddLocalLayers(Vector3[] pos, Quaternion[] q, StudioAnimLibrary.Sequence s, float cycle, float weight, float time, int depth)
        {
            if ((s.flags & StudioAnimLibrary.Local) == 0) return;
            foreach (var layer in s.autoLayers)
            {
                if ((layer.flags & StudioAnimLibrary.AlLocal) == 0) continue;
                float layerCycle = cycle, layerWeight = weight;
                if (layer.start != layer.end)
                {
                    layerWeight = LayerRamp(layer, cycle, weight, out bool skip);
                    if (skip) continue;
                    layerCycle = (cycle - layer.start) / (layer.end - layer.start);
                }
                AccumulatePose(pos, q, layer.sequence, layerCycle, layerWeight, time, depth + 1);
            }
        }

        public void CalcAutoplaySequences(Vector3[] pos, Quaternion[] q, float realTime)
        {
            foreach (var s in lib.Sequences)
            {
                if ((s.flags & StudioAnimLibrary.Autoplay) == 0) continue;
                float cycle = realTime * lib.CyclesPerSecond(s, PoseParameters);
                cycle -= (int)cycle;
                AccumulatePose(pos, q, s.index, cycle, 1, realTime);
            }
        }
    }
}
