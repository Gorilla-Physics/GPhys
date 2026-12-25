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

namespace GPhys.Types.Choreo
{
    public sealed class ChoreoAnimator : MonoBehaviour, IChoreoAnimationDriver
    {
        public Animator animator;
        public int sequenceLayer, gestureLayer = 1;
        int Layer(ChoreoEvent e) => e.type == EventType.Gesture ? gestureLayer : sequenceLayer;
        public void Begin(ChoreoEvent source)
        {
            animator.Play(Animator.StringToHash(source.param), Layer(source), 0);
        }
        public void Sample(ChoreoEvent source, float cycle, float weight)
        {
            int layer = Layer(source);
            if (layer > 0) animator.SetLayerWeight(layer, weight);
            animator.Play(Animator.StringToHash(source.param), layer, cycle);
        }
        public void End(ChoreoEvent source)
        {
            int layer = Layer(source);
            if (layer > 0) animator.SetLayerWeight(layer, 0);
        }
    }
}
