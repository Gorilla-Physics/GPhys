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

namespace GPhys.Types.Blobulator
{
    public struct ImpParticle
    {
        public Vector3 Center;
        public float FieldRScaleSq;
        public float Scale;

        public ImpParticle(Vector3 centerSourceUnits, float scale)
        {
            Center = centerSourceUnits;
            FieldRScaleSq = 1.0f;
            Scale = 1.0f;
            SetFieldScale(scale);
        }

        public void SetFieldScale(float scale)
        {
            Scale = scale;
            if (scale > 1.0f) scale = 1.0f;
            if (scale <= 0.0f) scale = 0.001f;
            float fieldRScale = 1.0f / scale;
            FieldRScaleSq = fieldRScale * fieldRScale;
        }
    }

    public struct BlobPortalMatrix
    {
        public float M00, M01, M02, M03;
        public float M10, M11, M12, M13;
        public float M20, M21, M22, M23;

        public static BlobPortalMatrix FromAxes(Vector3 forward, Vector3 left, Vector3 up, Vector3 originSourceUnits)
        {
            BlobPortalMatrix m;
            m.M00 = forward.x; m.M01 = left.x; m.M02 = up.x; m.M03 = originSourceUnits.x;
            m.M10 = forward.y; m.M11 = left.y; m.M12 = up.y; m.M13 = originSourceUnits.y;
            m.M20 = forward.z; m.M21 = left.z; m.M22 = up.z; m.M23 = originSourceUnits.z;
            return m;
        }

        public static BlobPortalMatrix FromPortalTransform(Vector3 positionMeters, Quaternion rotation)
        {
            Vector3 forward = rotation * Vector3.forward;
            Vector3 left = rotation * Vector3.left;
            Vector3 up = rotation * Vector3.up;
            Vector3 origin = SourceUnits.ToSource(positionMeters) - forward * 5.0f;
            return FromAxes(forward, left, up, origin);
        }

        public BlobPortalMatrix Inverted()
        {
            BlobPortalMatrix o;
            o.M00 = M00; o.M01 = M10; o.M02 = M20;
            o.M10 = M01; o.M11 = M11; o.M12 = M21;
            o.M20 = M02; o.M21 = M12; o.M22 = M22;
            o.M03 = -(M03 * o.M00 + M13 * o.M01 + M23 * o.M02);
            o.M13 = -(M03 * o.M10 + M13 * o.M11 + M23 * o.M12);
            o.M23 = -(M03 * o.M20 + M13 * o.M21 + M23 * o.M22);
            return o;
        }
    }
}
