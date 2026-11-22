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
using YuetilitySoftbody;

namespace YuetilitySoftbody
{
    [System.Serializable]
    public class PDTuning
    {
        [HideInInspector]
        public Transform TransTraget;
        [HideInInspector]
        public Vector3 Tensor = Vector3.one * 0.1f;

        public float PositionProportional = 100f;
        public float PositionDerivative = 10f;

        [HideInInspector]
        public float RotationProportional = 1f;
        [HideInInspector]
        public float RotationDerivative = 0.1f;
        [HideInInspector]
        public float maxDepenetrationVelocity = 1f;
    }
}
