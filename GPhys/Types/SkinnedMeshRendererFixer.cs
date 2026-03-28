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

namespace GPhys.Types
{
    public class SkinnedMeshRendererFixer : MonoBehaviour
    {
        public void Update()
        {
            // this makes the skinned mesh renderer happy
            transform.position = new Vector3(transform.position.x, transform.position.y + 0.0001f, transform.position.z);
            // dont know why, but im assuming this small movement forces the skinned mesh renderer to update properly
        }
    }
}
