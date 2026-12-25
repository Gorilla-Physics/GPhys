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

using GorillaLocomotion;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.Types
{
    // hl2's splashes, for anything that ends up in the water.
    internal static class WaterEffects
    {
        const float HU = HL2FXLibrary.HU;
        const float BubblesPerInch = .05f;
        static float nextSound;

        static bool TryBounds(GPhysWaterVolume volume, out Bounds bounds)
        {
            bounds = default;
            if (!volume || !volume.water || !volume.water.isActiveAndEnabled || !volume.water.TryGetComponent<Collider>(out var collider)) return false;
            bounds = collider.bounds;
            return true;
        }

        internal static bool Inside(Vector3 point, out float surface)
        {
            surface = 0f;
            var volumes = Plugin.Instance ? Plugin.Instance.allWaterVolumes : null;
            if (volumes == null) return false;
            foreach (var volume in volumes)
            {
                if (!TryBounds(volume, out var bounds) || !bounds.Contains(point)) continue;
                surface = bounds.max.y;
                return true;
            }
            return false;
        }

        // where something going down goes through the top.
        internal static bool Enters(Vector3 from, Vector3 to, out Vector3 at)
        {
            at = to;
            var volumes = Plugin.Instance ? Plugin.Instance.allWaterVolumes : null;
            if (volumes == null || to.y >= from.y) return false;
            foreach (var volume in volumes)
            {
                if (!TryBounds(volume, out var bounds) || from.y <= bounds.max.y || to.y >= bounds.max.y) continue;
                var through = Vector3.Lerp(from, to, Mathf.InverseLerp(from.y, to.y, bounds.max.y));
                if (through.x < bounds.min.x || through.x > bounds.max.x || through.z < bounds.min.z || through.z > bounds.max.z) continue;
                at = through;
                return true;
            }
            return false;
        }

        // scale is valve's, 8 is about one bullet.
        internal static void Splash(Vector3 surface, float scale)
        {
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.WaterSplash(surface, Vector3.up, scale);
            else if (GTWaterSplashManager.Instance) GTWaterSplashManager.Instance.SpawnSplash(surface, Quaternion.identity, scale / 16f);

            // twelve pellets land at once and only need the one.
            if (Time.time < nextSound) return;
            nextSound = Time.time + .05f;
            var clip = GSounds.Get("water_splash" + Random.Range(1, 4));
            if (clip) ComponentExtensions.PlayClipAtPoint(clip, surface, .7f);
        }

        internal static void Bullet(Vector3 from, Vector3 to, float minSplash = 4f, float maxSplash = 8f)
        {
            if (Enters(from, to, out var surface))
            {
                Splash(surface, Random.Range(minSplash, maxSplash));
                from = surface + Vector3.down * .01f;
            }

            // nobody can see them from up there, valve skips them too.
            var head = GTPlayer.Instance ? GTPlayer.Instance.headCollider : null;
            if (!HL2FXLibrary.Ready || !head || !Inside(head.transform.position, out _) || !Inside(from, out float top)) return;
            to = Vector3.MoveTowards(from, to, 400f * HU);
            int count = (int)(Vector3.Distance(from, to) / HU * BubblesPerInch + Random.value);
            if (count > 0) HL2FXLibrary.Instance.Bubbles(from, to, count, top);
        }
    }
}
