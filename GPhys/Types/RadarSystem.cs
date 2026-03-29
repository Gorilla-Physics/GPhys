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
using UnityEngine;

namespace GPhys.Types
{
    public interface IRadarTrackable
    {
        Vector3 Position { get; }
        string RadarTag { get; }
        GameObject GameObject { get; }
    }

    public class RadarSystem : Singleton<RadarSystem>
    {
        private readonly List<IRadarTrackable> _targets = new List<IRadarTrackable>();

        public event Action<IRadarTrackable> TargetRegistered;

        public event Action<IRadarTrackable> TargetUnregistered;

        public void RegisterTarget(IRadarTrackable target)
        {
            if (target == null || _targets.Contains(target))
                return;

            _targets.Add(target);
            TargetRegistered?.Invoke(target);
        }

        public void UnregisterTarget(IRadarTrackable target)
        {
            if (target == null || !_targets.Remove(target))
                return;

            TargetUnregistered?.Invoke(target);
        }

        public IReadOnlyList<IRadarTrackable> GetAllTargets() => _targets;

        public IEnumerable<IRadarTrackable> GetTargetsByTag(string tag)
        {
            foreach (var t in _targets)
                if (t.RadarTag == tag)
                    yield return t;
        }

        public IEnumerable<IRadarTrackable> GetTargetsInRange(Vector3 center, float radius)
        {
            float sqrRadius = radius * radius;
            foreach (var t in _targets)
                if ((t.Position - center).sqrMagnitude <= sqrRadius)
                    yield return t;
        }
    }
}
