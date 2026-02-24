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
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.Healers
{
    public class Battery : MonoBehaviour
    {
        public void OnTriggerEnter(Collider other)
        {
            if (
                other != GorillaTagger.Instance.bodyCollider
                && other != GorillaTagger.Instance.headCollider && other.transform.root != GorillaTagger.Instance.transform
            )
            {
                return;
            }
            GTHealth.Instance.PowerUpShield(Random.Range(25f, 45f));
            Destroy(this.gameObject, 0.0001f);
        }
    }
}
