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

using System;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    internal static class NpcPossessionViews
    {
        private static readonly Dictionary<string, Vector3> Eyes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["RetroBarnacle_P"] = new Vector3(0f, -.315f, .39f),
            ["Tentacle_P"] = new Vector3(0f, -2.45f, 1.45f),
            ["NextBot_P"] = new Vector3(0f, -.138f, .1f),
            ["Headcrab_P"] = new Vector3(-0.141f, 16.907f, 8.920f),
            ["SlowHeadcrab_P"] = new Vector3(-0.691f, 5.552f, 6.178f),
            ["RetroHeadcrab_P"] = new Vector3(-0.003f, 0.143f, 0.165f),
            ["PoisonHeadcrab_P"] = new Vector3(-0.933f, 5.053f, 6.568f),
            ["BabyHeadcrab_P"] = new Vector3(0.138f, 4.964f, 4.541f),
            ["StarvedHoundeye_P"] = new Vector3(0.859f, 48.800f, 48.138f),
            ["RetroBullsquid_P"] = new Vector3(-0.002f, 0.516f, 0.631f),
            ["Bullsquid_P"] = new Vector3(-2.338f, 48.148f, 129.524f),
            ["Barnacle_P"] = new Vector3(0.357f, -2.524f, 2.261f),
            ["Strider_P"] = new Vector3(-0.196f, -0.125f, 3.041f),
            ["Advisor_P"] = new Vector3(0f, -0.380f, 1.050f),
            ["Gonarch_P"] = new Vector3(-0.058f, 2.229f, 3.459f),
            ["Nihilanth_P"] = new Vector3(0.021f, 1.500f, 8.104f),
            ["CityScanner_P"] = new Vector3(-0.010f, 0.047f, 0.532f),
            ["ShieldScanner_P"] = new Vector3(0.129f, 0.011f, 0.445f),
            ["ManHack_P"] = new Vector3(-0.030f, 0.040f, 0.146f),
            ["Antlion_P"] = new Vector3(0.592f, 15.116f, 34.869f),
            ["AntlionGuard_P"] = new Vector3(-0.127f, 2.560f, 1.204f),
            ["AntlionGuardian_P"] = new Vector3(-0.127f, 2.560f, 1.204f),
            ["Turret_P"] = new Vector3(0.000f, 0.101f, 0.658f),
            ["MiniTurret_P"] = new Vector3(-0.003f, -0.024f, 0.300f),
            ["Sentry_P"] = new Vector3(0.000f, 0.888f, 0.261f),
            ["Manta_P"] = new Vector3(0.174f, 0.279f, 4.260f),
            ["XenTree_P"] = new Vector3(0.106f, 2.252f, 2.403f),
            ["Gargantua_P"] = new Vector3(0.055f, 2.999f, 1.980f),
            ["RollerMine_P"] = new Vector3(0.009f, 0.041f, 0.359f),
            ["XenSpore_P"] = new Vector3(-0.081f, 1.906f, 0.917f),
            ["XenSporeMedium_P"] = new Vector3(-0.097f, 1.906f, 0.917f),
            ["XenSporeSmall_P"] = new Vector3(-0.097f, 1.923f, 1.096f),
            ["Vortigaunt"] = new Vector3(0.118f, 0.936f, 0.341f),
            ["AGrunt_P"] = new Vector3(-0.025f, 1.371f, 0.234f),
            ["Hornet_P"] = new Vector3(0f, 0.009f, 0.112f),
            ["AlienController_P"] = new Vector3(0.000f, 1.459f, 0.848f),
            ["RetroOsprey_P"] = new Vector3(0.003f, -0.594f, 5.397f),
            ["RetroApache_P"] = new Vector3(0.036f, -0.713f, 3.239f),
            ["RetroZombie_P"] = new Vector3(0.023f, 1.170f, 0.386f),
            ["Ichthyosaur_P"] = new Vector3(0.940f, 1.017f, 3.856f),
            ["Leech_P"] = new Vector3(0.072f, 0.007f, 0.212f),
            ["Snark_P"] = new Vector3(0.004f, 0.080f, 0.095f),
            ["SnarkNest_P"] = new Vector3(-0.011f, 0.132f, 0.412f),
            ["Hassasin_P"] = new Vector3(0.025f, 1.224f, 0.237f),
            ["HGrunt_P"] = new Vector3(-0.031f, 1.283f, 0.317f),
            ["Shockroach_P"] = new Vector3(-0.008f, 0.154f, 0.461f),
            ["Voltigore_P"] = new Vector3(0.022f, 1.332f, 1.571f),
            ["VoltigoreBaby_P"] = new Vector3(0f, 0.444f, 0.546f),
            ["ShockTrooper_P"] = new Vector3(-0.005f, 1.365f, 0.736f),
            ["Geneworm_P"] = new Vector3(0.410f, 2.833f, 18.346f),
            ["Archer_P"] = new Vector3(-0.039f, 0.423f, 1.470f),
            ["HunterChopper_P"] = new Vector3(0.000f, 0.558f, 6.962f),
            ["Hunter_P"] = new Vector3(0.110f, 1.456f, 0.486f),
            ["MiniStrider_P"] = new Vector3(0.031f, 1.455f, 0.432f),
            ["Dropship_P"] = new Vector3(0.037f, 3.326f, 2.243f),
            ["OralShip_P"] = new Vector3(0.311f, 3.189f, 7.665f),
            ["Stalker_P"] = new Vector3(0.007f, 1.214f, 0.312f),
            ["Ka27_P"] = new Vector3(-0.021f, 1.253f, 7.300f),
            ["CombineMine_P"] = new Vector3(0.119f, 0.128f, 0.381f),
            ["FloorTurret_P"] = new Vector3(-0.020f, 1.373f, 0.375f),
            ["CeilingTurret_P"] = new Vector3(0f, -0.950f, 0.300f),
            ["GroundTurret_P"] = new Vector3(0f, 0.950f, 0.300f),
            ["CombineCamera_P"] = new Vector3(0f, -0.950f, 0.300f),
            ["MissileDefense_P"] = new Vector3(-0.001f, 0.792f, 0.441f),
            ["CrabSynth_P"] = new Vector3(-0.024f, 0.851f, 3.492f),
            ["BigMama_P"] = new Vector3(0.100f, 3.445f, 1.957f),
            ["MortarSynth_P"] = new Vector3(0.000f, 0.104f, 0.644f),
            ["RetroAflock_P"] = new Vector3(0.011f, 0.180f, 0.151f),
            ["Boid_P"] = new Vector3(0f, 0.021f, 0.123f),
            ["XenPlantLight_P"] = new Vector3(-0.617f, 0.681f, 0.164f),
            ["Protozoan_P"] = new Vector3(0.077f, 0.256f, 0.757f),
            ["Chumtoad_P"] = new Vector3(0.000f, 0.235f, 0.312f),
            ["Hair_P"] = new Vector3(0.049f, 0.736f, 0.014f),
            ["Bug_P"] = new Vector3(0.000f, 0.000f, 0.055f),
            ["Roach_P"] = new Vector3(0.006f, 0.053f, 0.099f),
            ["LambdaHunterChopper_P"] = new Vector3(0.000f, 0.415f, 6.049f),
            ["Dog_P"] = new Vector3(-0.059f, 1.590f, 1.095f),
        };

        internal static Vector3? Find(string instanceName)
        {
            const string clone = "(Clone)";
            if (instanceName.EndsWith(clone, StringComparison.Ordinal))
                instanceName = instanceName.Substring(0, instanceName.Length - clone.Length);
            return Eyes.TryGetValue(instanceName, out var eye) ? eye : null;
        }
    }
}
