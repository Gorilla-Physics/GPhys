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

namespace GPhys.Types.Choreo
{

    internal sealed class CitizenFlex
    {
        struct Shape
        {
            public SkinnedMeshRenderer renderer;
            public int index, desc;
            public bool delayed;
            public Vector4 targets;
        }
        readonly List<Shape> shapes = new();
        readonly float[] current = new float[SourceTables.Descs.Length], previous = new float[SourceTables.Descs.Length];
        readonly List<Renderer> eyes = new();
        readonly MaterialPropertyBlock block = new();
        Transform head;
        static readonly int yaw = FlexRules.Controller("head_rightleft"), pitch = FlexRules.Controller("head_updown"),
            tilt = FlexRules.Controller("head_tilt");
        public void Bind(SkinnedMeshRenderer renderer)
        {
            var mesh = renderer.sharedMesh;
            if (mesh.blendShapeCount == 0 || !mesh.GetBlendShapeName(0).StartsWith("V44:", StringComparison.Ordinal)) return;
            if (!head && renderer.bones.Length == 2 && renderer.bones[1].name == "ValveBiped.Bip01_Head1")
                head = renderer.bones[1];
            if (renderer.sharedMaterial && renderer.sharedMaterial.HasProperty("_Iris")) eyes.Add(renderer);
            if (!CitizenShapes.Meshes.TryGetValue(mesh.name, out var channels) || channels.Length != mesh.blendShapeCount)
                throw new InvalidOperationException("Citizen shape table mismatch on " + mesh.name);
            for (int i = 0; i < channels.Length; i++)
            {
                var channel = channels[i];
                shapes.Add(new Shape { renderer = renderer, index = i, desc = channel.desc, delayed = channel.delayed,
                    targets = CitizenShapes.Ramps[channel.ramp] });
            }
        }

        public void Aim(Transform target, float[] controls)
        {
            if (head) head.localRotation = Quaternion.Euler(controls[tilt], -controls[yaw], controls[pitch]);
            Vector4 point = target ? (Vector4)target.position : Vector4.zero;
            point.w = target ? 1 : 0;
            foreach (var eye in eyes)
            {
                if (!eye) continue;
                eye.GetPropertyBlock(block);
                block.SetVector("_Target", point);
                if (head)
                {
                    var mat = eye.sharedMaterial;
                    var pivot = head.localPosition;
                    var q = head.localRotation;
                    block.SetVector("_Origin", pivot + q * ((Vector3)mat.GetVector("_Origin") - pivot));
                    block.SetVector("_Forward", q * (Vector3)mat.GetVector("_Forward"));
                    block.SetVector("_Up", q * (Vector3)mat.GetVector("_Up"));
                }
                eye.SetPropertyBlock(block);
            }
        }

        static void Lids(float[] d)
        {
            float Lid(int n, float a, float b, float c) => .5f * Mathf.Sin(d[n+1] * Mathf.Asin(2*a) +
                d[n+2] * Mathf.Asin(2*b) + d[n+3] * Mathf.Asin(2*c));
            for (int i = 0; i <= 8; i += 8)
            {
                d[i] = Lid(i, -.166f, .1405f, .2104f);
                d[i+4] = Lid(i+4, -.3399f, -.256f, -.1001f);
            }
        }

        public static float Ramp(float x, Vector4 t) =>
            x <= t.x || x >= t.w ? 0 : x < t.y ? (x-t.x)/(t.y-t.x) : x > t.z ? (t.w-x)/(t.w-t.z) : 1;

        public void Apply(float[] desc, float dt)
        {
            if (shapes.Count == 0) return;
            float decay = Mathf.Pow(.8f, Mathf.Max(0, dt) / .033f);
            for (int i = 0; i < desc.Length; i++)
                previous[i] = Mathf.Lerp(desc[i], previous[i], decay);
            desc.CopyTo(current, 0);
            Lids(current);
            Lids(previous);
            foreach (var s in shapes)
                if (s.renderer) s.renderer.SetBlendShapeWeight(s.index,
                    100 * Ramp((s.delayed ? previous : current)[s.desc], s.targets));
        }
    }

    internal static class CitizenShapes
    {
        public static readonly Vector4[] Ramps =
        {
            new Vector4(0.0f, 0.5f, 0.5f, 1.0f),
            new Vector4(0.5f, 1.0f, 10.0f, 11.0f),
            new Vector4(0.0f, 1.0f, 10.0f, 11.0f),
            new Vector4(0.0f, 0.800000011920929f, 0.800000011920929f, 1.0f),
            new Vector4(0.800000011920929f, 1.0f, 10.0f, 11.0f),
            new Vector4(-11.0f, -10.0f, -0.16599999368190765f, 0.1404999941587448f),
            new Vector4(0.1404999941587448f, 0.21040000021457672f, 10.0f, 11.0f),
            new Vector4(-11.0f, -10.0f, -0.3398999869823456f, -0.25600001215934753f),
            new Vector4(-0.25600001215934753f, -0.10010000318288803f, 10.0f, 11.0f),
        };
        public static readonly Dictionary<string, (int desc, bool delayed, int ramp)[]> Meshes = new()
        {
            ["mouth"] = new (int, bool, int)[]
            {
                (27, false, 0), (27, true, 0), (28, false, 0), (28, true, 0), (27, false, 1),
                (27, true, 1), (28, false, 1), (28, true, 1), (29, false, 2), (29, true, 2),
                (30, false, 2), (30, true, 2), (31, false, 2), (31, true, 2), (32, false, 2),
                (32, true, 2), (33, false, 2), (33, true, 2), (34, false, 2), (34, true, 2),
                (35, false, 2), (35, true, 2), (36, false, 2), (36, true, 2), (39, false, 2),
                (39, true, 2), (40, false, 2), (40, true, 2), (41, false, 2), (41, true, 2),
                (42, false, 2), (42, true, 2), (43, false, 3), (43, true, 3), (44, false, 3),
                (44, true, 3), (43, false, 4), (43, true, 4), (44, false, 4), (44, true, 4),
                (45, false, 2), (45, true, 2), (46, false, 2), (46, true, 2), (47, false, 2),
                (47, true, 2), (48, false, 2), (48, true, 2), (49, false, 2), (49, true, 2),
                (50, false, 2), (50, true, 2), (52, false, 2), (52, true, 2), (53, false, 2),
                (53, true, 2), (54, false, 2), (54, true, 2), (55, false, 2), (55, true, 2),
                (56, false, 2), (56, true, 2), (57, false, 2), (57, true, 2), (58, false, 2),
                (58, true, 2), (59, false, 2), (59, true, 2), (60, false, 2), (60, true, 2),
            },
            ["van_facemap"] = new (int, bool, int)[]
            {
                (0, false, 5), (0, true, 5), (0, false, 6), (0, true, 6), (4, false, 7),
                (4, true, 7), (4, false, 8), (4, true, 8), (8, false, 5), (8, true, 5),
                (8, false, 6), (8, true, 6), (12, false, 7), (12, true, 7), (12, false, 8),
                (12, true, 8), (18, false, 2), (18, true, 2), (19, false, 2), (19, true, 2),
                (20, false, 2), (20, true, 2), (21, false, 2), (21, true, 2), (22, false, 2),
                (22, true, 2), (23, false, 2), (23, true, 2), (24, false, 2), (24, true, 2),
                (25, false, 2), (25, true, 2), (26, false, 2), (26, true, 2), (27, false, 0),
                (27, true, 0), (28, false, 0), (28, true, 0), (27, false, 1), (27, true, 1),
                (28, false, 1), (28, true, 1), (29, false, 2), (29, true, 2), (30, false, 2),
                (30, true, 2), (31, false, 2), (31, true, 2), (32, false, 2), (32, true, 2),
                (33, false, 2), (33, true, 2), (34, false, 2), (34, true, 2), (35, false, 2),
                (35, true, 2), (36, false, 2), (36, true, 2), (37, false, 2), (37, true, 2),
                (38, false, 2), (38, true, 2), (39, false, 2), (39, true, 2), (40, false, 2),
                (40, true, 2), (41, false, 2), (41, true, 2), (42, false, 2), (42, true, 2),
                (43, false, 3), (43, true, 3), (44, false, 3), (44, true, 3), (43, false, 4),
                (43, true, 4), (44, false, 4), (44, true, 4), (45, false, 2), (45, true, 2),
                (46, false, 2), (46, true, 2), (47, false, 2), (47, true, 2), (48, false, 2),
                (48, true, 2), (49, false, 2), (49, true, 2), (50, false, 2), (50, true, 2),
                (51, false, 2), (51, true, 2), (52, false, 2), (52, true, 2), (53, false, 2),
                (53, true, 2), (54, false, 2), (54, true, 2), (55, false, 2), (55, true, 2),
                (56, false, 2), (56, true, 2), (57, false, 2), (57, true, 2), (58, false, 2),
                (58, true, 2), (59, false, 2), (59, true, 2), (60, false, 2), (60, true, 2),
            },
            ["dark_eyeball_l"] = new (int, bool, int)[]
            {
                (8, false, 5), (8, true, 5), (8, false, 6), (8, true, 6), (12, false, 7),
                (12, true, 7), (12, false, 8), (12, true, 8), (18, false, 2), (18, true, 2),
                (19, true, 2), (20, false, 2), (20, true, 2), (22, false, 2), (23, false, 2),
                (23, true, 2), (24, false, 2), (24, true, 2), (25, false, 2), (25, true, 2),
                (26, false, 2), (26, true, 2), (37, false, 2), (37, true, 2), (38, false, 2),
                (38, true, 2), (40, false, 2), (40, true, 2),
            },
            ["dark_eyeball_r"] = new (int, bool, int)[]
            {
                (0, false, 5), (0, true, 5), (0, false, 6), (0, true, 6), (4, false, 7),
                (4, true, 7), (4, false, 8), (4, true, 8), (18, false, 2), (18, true, 2),
                (19, false, 2), (19, true, 2), (21, false, 2), (21, true, 2), (22, true, 2),
                (23, false, 2), (23, true, 2), (24, false, 2), (24, true, 2), (25, false, 2),
                (25, true, 2), (26, false, 2), (26, true, 2), (37, false, 2), (37, true, 2),
                (39, false, 2), (39, true, 2), (40, false, 2), (40, true, 2),
            },
        };
    }
}
