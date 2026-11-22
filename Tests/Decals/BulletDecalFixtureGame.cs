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

using System.Collections.Generic;
using UnityEngine;
using SurfaceType = GPhys.Types.ImpactSoundManager.SurfaceType;

internal sealed class VRRig : MonoBehaviour { }

internal sealed class GorillaTagger : MonoBehaviour
{
    internal static GorillaTagger Instance;
    internal VRRig offlineVRRig;

    private void Awake() => Instance = this;
}

namespace GorillaLocomotion
{
    internal sealed class GTPlayer : MonoBehaviour
    {
        internal static GTPlayer Instance;
        internal readonly List<SurfaceType> materialData = new();
        internal Collider bodyCollider, headCollider;

        private void Awake() => Instance = this;
    }
}

namespace GPhys
{
    internal sealed class Plugin
    {
        internal static Plugin Instance => null;
        internal AssetBundle AssetBundle => null;
    }
}

namespace GPhys.Abstracts
{
    internal sealed class GNPC : MonoBehaviour
    {
        internal string NpcClass;
        internal Color BloodColor;
        internal bool CanBleed = true;
        internal bool Deflect;
        internal float BloodAlpha = -999f;
        internal Color GetBloodColor() => BloodColor;
        internal bool DeflectProjectiles() => Deflect;
        internal float GetBloodAlpha() => BloodAlpha;
        internal float GetBleedEffectSize() => 1f;
    }
}

namespace GPhys.Types.Objects
{
    internal sealed class PhysicObject : MonoBehaviour
    {
        internal SurfaceType surfaceType;
    }
}

namespace GPhys.Types
{
    internal sealed class ImpactSoundManager
    {
        internal enum SurfaceType { Body, Cardboard, Concrete, Flesh, Glass, Metal, Plaster, Plastic, Rubber, Wood }
        internal static readonly ImpactSoundManager Instance = new();

        internal SurfaceType GTagSurfaceTypeToGPhysSurfaceType(int index) =>
            GorillaLocomotion.GTPlayer.Instance.materialData[index];
    }

    internal sealed class FixtureSurfaceIndex : MonoBehaviour
    {
        internal int Index = -1;
    }

    internal static class FixtureSurfaceExtensions
    {
        internal static int GetSurfaceOverrideIndex(this Collider collider) =>
            collider.TryGetComponent<FixtureSurfaceIndex>(out var surface) ? surface.Index : -1;
    }
}
