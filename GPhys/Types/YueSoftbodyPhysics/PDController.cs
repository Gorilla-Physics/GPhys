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
    public class PDController
    {
        private Vector3 PD;

        private Vector3 LastE;
        private Vector3 P;
        private Vector3 D;

        public Vector3 CalculatePD(Vector3 e, float pk, float dk)
        {
            P = e * pk;
            D = ((e - LastE) / Time.fixedDeltaTime) * dk;



            PD = P + D;

            LastE = e;

            return PD;
        }
        public Vector3 CalculatePD(Vector3 e, float pk, float dk, bool b)
        {
            P = e * pk;
            D = ((e - LastE) / Time.fixedDeltaTime) * dk;


            PD = P + D;

            LastE = e;

            return PD;
        }
    }
}
