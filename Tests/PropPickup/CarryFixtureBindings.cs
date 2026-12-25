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
    internal sealed class PhysicObject : MonoBehaviour
    {
        internal Rigidbody rb;
        internal bool GibDebris;
    }

    internal sealed class Door : MonoBehaviour { }
}

namespace GPhys.Types
{
    internal static class ImpactSoundManager
    {
        internal enum ImpactType { ImpactSoft, ImpactHard }
    }

    internal static class ComponentExtensions
    {
        internal static void PlayImpactSound(this RaycastHit hit, ImpactSoundManager.ImpactType type, float volume) { }
        internal static void PlayBodySound(Vector3 point, ImpactSoundManager.ImpactType type, float volume) { }
        internal static void PlayStriderBodySound(Vector3 point, ImpactSoundManager.ImpactType type, float volume) { }
    }
}

namespace GPhys.PhysNetwork
{
    internal sealed class NetworkedObject : MonoBehaviour { internal bool isMine; }
}

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcActor : MonoBehaviour
    {
        internal bool IsPushable { get; set; }
    }
}
