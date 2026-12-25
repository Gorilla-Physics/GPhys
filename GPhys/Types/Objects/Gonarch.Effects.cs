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

using UnityEngine;

namespace GPhys.Types.Objects
{
    // where a shot really lands on her, and what comes out.
    public partial class Gonarch
    {
        // shots can stop at her hull, which has a lot of air in it. source traces against hitboxes, so find the nearest one.
        Vector3 OnBody(Vector3 point, out int group)
        {
            group = 0;
            var boxes = Rig ? Rig.Face.Hitboxes : null;
            if (boxes == null) return point;
            Vector3 best = point;
            float nearest = float.MaxValue;
            foreach (var box in boxes)
            {
                var bone = Rig.Bones[box.bone];
                Vector3 local = bone.InverseTransformPoint(point);
                Vector3 at = bone.TransformPoint(Vector3.Max(box.min, Vector3.Min(box.max, local)));
                float distance = (at - point).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                best = at;
                group = box.group;
            }
            return best;
        }

        internal int GroupAt(Vector3 point)
        {
            OnBody(point, out int group);
            return group;
        }

        // same as a normal antlion, marks and all.
        internal override bool HasAntlionBlood => true;
        public override Color GetBloodColor() => new Color(.5f, 1f, .5f, 1f);

        // her shell takes most of it and throws sparks instead of blood.
        public override void OnBleedEffect(Vector3 hit, float size = 1f)
        {
            hit = OnBody(hit, out int group);
            if (group == Shell) Usings.SpawnRic(hit, Quaternion.LookRotation(hit - WorldSpaceCenter()));
            else base.OnBleedEffect(hit, size);
        }

        internal override bool PaintBlood(Vector3 point, Vector3 direction) => GroupAt(point) == Shell;
    }
}
