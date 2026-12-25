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

// the bits of the game HeadcrabCanister.cs talks to that the headcrab fixture doesnt have.
using UnityEngine;
using GPhys.Abstracts;

namespace GPhys.PhysNetwork { public class NetworkedObject : MonoBehaviour { public bool isMine = true; } }

public class CanisterDummy : GNPC { }

namespace GPhys.Types
{
    public partial class HL2FXLibrary
    {
        public class SmokeTrail
        {
            public float spawnRate, particleLifetime, startSize, endSize, spawnRadius, minSpeed, maxSpeed, minDirectedSpeed, maxDirectedSpeed, opacity;
            public Color startColor;
            public void SetLifetime(float lifetime) { }
            public void Remove() { }
        }
        public SmokeTrail CreateSmokeTrail(Transform follow = null) => null;
    }
}

namespace GPhys.Types.Objects
{
    public static class PhysGun
    {
        public static bool IsPlayerCollider(Collider hit) => hit && hit.GetComponentInParent<GorillaTagger>();
    }
    internal static class CombineTurrets
    {
        internal static float SoundLevelRadius(float db) => 1000f / (db > 50f ? 20f / (db - 50f) : 4f);
        internal static Material Particle;
        internal static Texture2D Smoke;
        internal static Material SpriteMaterial(string texture, string bucket)
        {
            var made = new Material(Particle);
            made.SetTexture("_MainTex", Smoke);
            made.SetFloat("_Mode", 1f);
            made.SetFloat("_AlphaScale", 1f);
            made.SetColor("_Tint", Color.white);
            return made;
        }
    }
}
