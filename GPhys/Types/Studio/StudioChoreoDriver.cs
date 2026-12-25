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
using GPhys.Types.Choreo;
using UnityEngine;

namespace GPhys.Types.Studio
{
    public sealed class StudioChoreoDriver : MonoBehaviour, IChoreoAnimationDriver, IFlexBoneDriver
    {
        public StudioAnimator Animator;
        public Action<Vector3, bool, float> OnAim;
        readonly Dictionary<ChoreoEvent, StudioAnimator.Layer> layers = new Dictionary<ChoreoEvent, StudioAnimator.Layer>();

        public void Begin(ChoreoEvent source) => Begin(source, source.type == GPhys.Types.Choreo.EventType.Sequence ? -1 : 1);

        internal void Begin(ChoreoEvent source, int order)
        {
            if (!Animator || layers.ContainsKey(source)) return;
            int seq = Animator.LookupSequence(source.param);
            if (seq < 0) return;
            var layer = Animator.AddGesture(seq, false, 0, 0, order);
            layer.manual = true;
            layer.Weight = 0;
            layers[source] = layer;
        }

        public void Sample(ChoreoEvent source, float cycle, float weight)
        {
            if (!layers.TryGetValue(source, out var layer)) { Begin(source); if (!layers.TryGetValue(source, out layer)) return; }
            layer.cycle = Mathf.Clamp01(cycle);
            layer.Weight = Mathf.Clamp01(weight);
        }

        public void End(ChoreoEvent source)
        {
            if (!layers.TryGetValue(source, out var layer)) return;
            layers.Remove(source);
            if (Animator) Animator.Layers.Remove(layer);
        }

        public void StopAll()
        {
            if (Animator) foreach (var l in layers.Values) Animator.Layers.Remove(l);
            layers.Clear();
        }

        public void Controller(string name, float value) { }

        public void Aim(Vector3 targetMeters, bool face, float weight, ChoreoEvent source) => OnAim?.Invoke(targetMeters, face, weight);
    }
}
