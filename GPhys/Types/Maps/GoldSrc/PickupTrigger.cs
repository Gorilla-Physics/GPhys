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

namespace GPhys.Types.Maps.GoldSrc
{
    internal static class PickupTrigger
    {
        internal static void Attach(GameObject obj)
        {
            var pickup = obj.AddComponent<SphereCollider>();
            pickup.radius = .4f;
            pickup.isTrigger = true;
            if (!obj.TryGetComponent<Rigidbody>(out var body))
                body = obj.AddComponent<Rigidbody>();
            body.isKinematic = true;
        }
    }
}
