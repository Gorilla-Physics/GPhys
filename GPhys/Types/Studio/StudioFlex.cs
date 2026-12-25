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
using System.Globalization;
using GPhys.Types.Choreo;
using UnityEngine;

namespace GPhys.Types.Studio
{
    public sealed class StudioFlex
    {
        struct Shape
        {
            public SkinnedMeshRenderer renderer;
            public int index, desc;
            public bool delayed;
            public Vector4 ramp;
        }

        struct EyeBinding
        {
            public SkinnedMeshRenderer renderer;
            public Transform bone;
            public Vector3 origin, up, forward;
        }

        readonly List<Shape> shapes = new List<Shape>();
        readonly List<EyeBinding> eyes = new List<EyeBinding>();
        readonly float[] current = new float[SourceTables.Descs.Length], previous = new float[SourceTables.Descs.Length];
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly StudioRig rig;
        static readonly int targetId = Shader.PropertyToID("_Target"), originId = Shader.PropertyToID("_Origin"),
            forwardId = Shader.PropertyToID("_Forward"), upId = Shader.PropertyToID("_Up");

        public FlexProfile Profile => rig.Face.Flex;
        public int ShapeCount => shapes.Count;

        public StudioFlex(StudioRig rig)
        {
            this.rig = rig;
            var face = rig.Face;
            for (int m = 0; m < face.Meshes.Length && m < rig.Renderers.Length; m++)
            {
                var smr = rig.Renderers[m];
                var md = face.Meshes[m];
                if (md.eye != null)
                {
                    var bind = face.Bones[md.eye.bone].bindPose;
                    eyes.Add(new EyeBinding
                    {
                        renderer = smr,
                        bone = rig.Bones[md.eye.bone],
                        origin = bind.MultiplyPoint3x4(md.eye.origin),
                        up = bind.MultiplyVector(md.eye.up).normalized,
                        forward = bind.MultiplyVector(md.eye.forward).normalized,
                    });
                }
                var mesh = smr.sharedMesh;
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    var parts = mesh.GetBlendShapeName(i).Split(':');
                    if (parts.Length < 7 || parts[0] != "V44") continue;
                    shapes.Add(new Shape
                    {
                        renderer = smr,
                        index = i,
                        desc = int.Parse(parts[1], CultureInfo.InvariantCulture),
                        delayed = parts[2] == "1",
                        ramp = new Vector4(F(parts[3]), F(parts[4]), F(parts[5]), F(parts[6])),
                    });
                }
            }
        }

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        public void Run(ReadOnlySpan<float> controllers, Span<float> descs) => Profile.Run(controllers, descs);

        public void Apply(float[] desc, float dt)
        {
            float decay = Mathf.Pow(.8f, Mathf.Max(0, dt) / .033f);
            for (int i = 0; i < desc.Length; i++)
                previous[i] = Mathf.Lerp(desc[i], previous[i], decay);
            desc.CopyTo(current, 0);
            Profile.ApplyLids(current);
            Profile.ApplyLids(previous);
            foreach (var s in shapes)
                if (s.renderer) s.renderer.SetBlendShapeWeight(s.index,
                    100 * CitizenFlexRamp((s.delayed ? previous : current)[s.desc], s.ramp));
        }

        static float CitizenFlexRamp(float x, Vector4 t) =>
            x <= t.x || x >= t.w ? 0 : x < t.y ? (x - t.x) / (t.y - t.x) : x > t.z ? (t.w - x) / (t.w - t.z) : 1;

        public void UpdateEyes(Vector3? target)
        {
            var root = rig.transform;
            Vector4 point = target.HasValue ? (Vector4)target.Value : Vector4.zero;
            point.w = target.HasValue ? 1 : 0;
            foreach (var e in eyes)
            {
                if (!e.renderer || !e.bone) continue;
                var m = root.worldToLocalMatrix * e.bone.localToWorldMatrix;
                e.renderer.GetPropertyBlock(block);
                block.SetVector(targetId, point);
                block.SetVector(originId, m.MultiplyPoint3x4(e.origin));
                block.SetVector(forwardId, m.MultiplyVector(e.forward).normalized);
                block.SetVector(upId, m.MultiplyVector(e.up).normalized);
                e.renderer.SetPropertyBlock(block);
            }
        }

        public Vector3 EyeCenter()
        {
            if (eyes.Count == 0) return rig.Head ? rig.Head.position : rig.transform.position;
            var c = Vector3.zero;
            foreach (var e in eyes) c += e.bone.TransformPoint(e.origin);
            return c / eyes.Count;
        }
    }
}
