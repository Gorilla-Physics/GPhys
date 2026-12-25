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

namespace GPhys.Types
{
    // hl2_vehicle_radar.h, same order. info_radar_target's "type" key is one of these.
    public enum RadarContact { None = -1, Generic, MagnussonRdu, Dog, AllyInstallation, Enemy, LargeEnemy }

    public interface IRadarTrackable
    {
        Vector3 Position { get; }
        RadarContact Contact { get; }
        // meters. below zero means the whole map.
        float Reach { get; }
        GameObject GameObject { get; }
        void Spotted();
    }

    // everything that wants to be a dot on the jalopy's dashboard signs up here.
    public static class RadarSystem
    {
        private static readonly List<IRadarTrackable> targets = new();

        public static IReadOnlyList<IRadarTrackable> Targets => targets;

        public static void RegisterTarget(IRadarTrackable target)
        {
            if (target != null && !targets.Contains(target)) targets.Add(target);
        }

        public static void UnregisterTarget(IRadarTrackable target) => targets.Remove(target);
    }
}
