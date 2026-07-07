// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
using System.Text;
using UnityEngine;

namespace GPhys.Types.Human
{
    public class EyeController
    {
        public HumanRig baseRig;

        public enum EyeType
        {
            Left,
            Right
        }
        public EyeType Type;
        public Material EyeMaterial;

        public AnimationCurve EyeRotationCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(0.15f, 0.05f, 0.8f, 0.8f),
            new Keyframe(0.85f, 0.95f, 0.8f, 0.8f),
            new Keyframe(1f, 1f, 0f, 0f)
        );

        // since we use the offset for the eye rotation instead of the actual rotation, we need to store max UVs so we can make it so it doesnt stretch the texture when looking in a direction
        public Vector2 baseUV;
        public Vector2 firstOffset;
        public Vector2 maxLeftUV;
        public Vector2 maxRightUV;
        public Vector2 maxUpUV;
        public Vector2 maxDownUV;

        public void SetEyeMaterial(Material mat)
        {
            EyeMaterial = mat;

            // collect baseUV data
            baseUV = EyeMaterial.GetVector("_CentreUV");
            firstOffset = EyeMaterial.GetVector("_Offset");
            maxLeftUV = EyeMaterial.GetVector("_maxLeft");
            maxRightUV = EyeMaterial.GetVector("_maxRight");
            maxUpUV = EyeMaterial.GetVector("_maxUp");
            maxDownUV = EyeMaterial.GetVector("_maxDown");
        }

        public void LateUpdate()
        {

        }

        public void CalculateTiling()
        {
            // calculate the tiling based on the max UVs and the baseUV so that the eye texture does not stretch when looking in a direction
            Vector2 tiling = new Vector2(
                Mathf.Abs(maxRightUV.x - maxLeftUV.x),
                Mathf.Abs(maxUpUV.y - maxDownUV.y)
            );

            EyeMaterial.SetVector("_Tiling", tiling);
        }
    }
}
