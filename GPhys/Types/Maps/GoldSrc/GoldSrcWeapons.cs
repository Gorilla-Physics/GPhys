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
    internal static class GoldSrcWeapons
    {
        internal static BulletType? Projectile(MapEntity entity) => entity.ClassName switch
        {
            "func_tanklaser" => BulletType.Laser,
            "func_tankrocket" => BulletType.Rocket,
            "func_tankmortar" or "func_mortar_field" => BulletType.Mortar,
            "func_tank" => (int)entity.Number("bullet") switch
            {
                1 => BulletType.Pistol,
                2 => BulletType.Defense,
                3 => BulletType.Turret,
                _ => null
            },
            _ => null
        };

        internal static Quaternion Aim(MapEntity entity, Quaternion rest, Quaternion current, Vector3 direction, float deltaTime)
        {
            Vector3 local = Quaternion.Inverse(rest) * direction;
            float yaw = Mathf.Atan2(-local.z, local.x) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            float yawRange = Mathf.Abs(entity.Number("yawrange", 180f));
            float pitchRange = Mathf.Abs(entity.Number("pitchrange", 45f));
            yaw = Mathf.Clamp(yaw, -yawRange, yawRange);
            pitch = Mathf.Clamp(pitch, -pitchRange, pitchRange);
            Quaternion goal = rest * Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.forward);
            float rate = Mathf.Max(1f, Mathf.Max(entity.Number("yawrate", 180f), entity.Number("pitchrate", 180f)));
            return Quaternion.RotateTowards(current, goal,
                Mathf.Min(rate * deltaTime, Quaternion.Angle(current, goal) * (1f - Mathf.Exp(-18f * deltaTime))));
        }
    }
}
