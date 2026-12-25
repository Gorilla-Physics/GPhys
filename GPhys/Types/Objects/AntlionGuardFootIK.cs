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
using UnityEngine.Animations.Rigging;

namespace GPhys.Types.Objects
{
    public class AntlionGuardFootIK : LegIK
    {
        // Source chains stop at claw3 and foot. The claw's point is a fixed 60 units past the end of its chain.
        Transform hip, knee, foot, tip;
        Vector3 lastBend;

        public override void Bind(ILegIKHost legHost, string curve, LegIK[] legs)
        {
            Bind(legHost, curve, legs, !tip);
            Tune(LegTuning.AntlionGuard);
        }

        protected override void Update()
        {
            if (!tip) base.Update();
        }

        // Legs are ordered front left, front right, back left, back right, so diagonals add up to three.
        protected override bool StepsWith(LegIK other) =>
            group != null && Array.IndexOf(group, this) + Array.IndexOf(group, other) == 3;

        void ApplyPose(float dt, Vector2 weights, Vector3 travel, bool standing)
        {
            StepInPlace = standing;
            Solve(dt, tip.position, weights.x, weights.y, travel);
            Vector3 delta = DesiredPosition - tip.position;
            SolveIK(foot.position + delta, delta.sqrMagnitude > 1e-10f);
        }

        // Studio_SolveIK: bend at the knee the way the animation already does and leave the foot's rotation alone.
        void SolveIK(Vector3 targetFoot, bool move)
        {
            const float KNEEMAX_EPSILON = .9998f;
            Vector3 thigh = hip.position, ikKnee = knee.position - thigh, ikAnim = foot.position - thigh;
            float l1 = ikKnee.magnitude, l2 = Vector3.Distance(knee.position, foot.position);
            Vector3 bend = Vector3.ProjectOnPlane(ikKnee, ikAnim.normalized);
            if (ikAnim.magnitude < (l1 + l2) * KNEEMAX_EPSILON && bend.sqrMagnitude > .0004f)
                lastBend = host.LegRoot.InverseTransformDirection(bend.normalized);
            if (!move) return;

            Vector3 ikFoot = targetFoot - thigh;
            float minDist = Mathf.Max(Mathf.Abs(l1 - l2) * 1.15f, Mathf.Min(l1, l2) * .15f);
            float d = ikFoot.magnitude;
            if (d < minDist) ikFoot = ikAnim.normalized * minDist;
            else if (d > (l1 + l2) * KNEEMAX_EPSILON) ikFoot *= (l1 + l2) * KNEEMAX_EPSILON / d;
            d = ikFoot.magnitude;
            Vector3 forward = ikFoot / d;
            Vector3 up = Vector3.ProjectOnPlane(host.LegRoot.TransformDirection(lastBend), forward).normalized;
            float along = (l1 * l1 - l2 * l2 + d * d) / (2 * d);
            Vector3 newKnee = forward * along + up * Mathf.Sqrt(Mathf.Max(0, l1 * l1 - along * along));

            Quaternion rotation = foot.rotation;
            hip.rotation = Quaternion.FromToRotation(ikKnee, newKnee) * hip.rotation;
            knee.rotation = Quaternion.FromToRotation(foot.position - knee.position, thigh + ikFoot - knee.position) * knee.rotation;
            foot.rotation = rotation;
        }

        readonly struct Rule
        {
            public readonly int chain;
            public readonly float start, peak, tail, end;

            public Rule(int chain, int start, int peak, int tail, int end)
            {
                this.chain = chain;
                this.start = start;
                this.peak = peak;
                this.tail = tail;
                this.end = end;
            }
        }

        sealed class Track
        {
            readonly int last;
            readonly Rule[] rules;
            public Track(int last, params Rule[] rules) { this.last = last; this.rules = rules; }

            public Vector2 Sample(int chain, float phase, bool loop)
            {
                float frame = last * (loop ? Mathf.Repeat(phase, 1) : Mathf.Clamp(phase, 0, .9999f));
                if (Mathf.Abs(frame - Mathf.Round(frame)) < .00005f) frame = Mathf.Round(frame);
                Vector2 result = default;
                foreach (var r in rules)
                {
                    if (r.chain != chain) continue;
                    float f = r.end > last && frame < r.start ? frame + last : frame;
                    float t = f < r.start || f >= r.end ? 0 :
                        f < r.peak ? (f - r.start) / (r.peak - r.start) :
                        f < r.tail ? 1 : (r.end - f) / (r.end - r.tail);
                    float weight = t * t * (3 - 2 * t);
                    if (weight <= .001f)
                    {
                        if (!loop || r.end - r.start <= .75f * last) continue;
                        weight = .001f;
                        f = r.end - .001f * last;
                    }
                    result = new Vector2(weight, f >= r.peak && f < r.end ? weight : 0);
                }
                return result;
            }
        }

        static readonly Track hold = new(1, new(0,0,0,1,1), new(1,0,0,1,1), new(2,0,0,1,1), new(3,0,0,1,1));
        static readonly Track walk = new(20, new(0,6,11,21,26), new(1,16,21,31,36), new(2,14,19,29,34), new(3,4,9,20,24));
        static readonly Track run = new(12, new(0,7,10,16,19), new(1,11,14,20,23), new(2,4,8,13,16), new(3,8,12,17,20));
        static readonly Track pain = new(48,
            new(0,0,0,17,24), new(0,24,31,48,48), new(1,0,0,14,22), new(1,22,30,48,48),
            new(2,0,0,48,48), new(3,0,0,48,48));
        static readonly Track shove = new(42,
            new(0,0,0,2,5), new(0,5,8,42,42), new(1,0,0,3,6), new(1,6,10,42,42),
            new(2,0,0,42,42), new(3,0,0,42,42));
        static readonly Track roar = new(140,
            new(0,0,0,18,26), new(0,26,34,98,104), new(0,104,111,140,140),
            new(1,0,0,14,23), new(1,23,33,100,106), new(1,106,113,140,140),
            new(2,0,0,140,140), new(3,0,0,140,140));
        static readonly Track startCharge = new(36,
            new(0,0,0,14,18), new(0,18,23,29,32), new(0,32,36,36,36),
            new(1,0,0,10,15), new(1,15,20,27,30), new(1,30,34,36,36),
            new(2,0,0,27,31), new(2,31,35,36,36), new(3,0,0,25,30), new(3,30,35,36,36));
        static readonly Track charge = new(12,
            new(0,0,0,5,8), new(0,8,11,15,19), new(0,7,24,24,24),
            new(1,0,0,4,7), new(1,7,10,14,18), new(1,6,23,24,24),
            new(2,0,0,2,6), new(2,6,10,13,18), new(2,6,23,24,24),
            new(3,0,0,0,4), new(3,4,9,12,16), new(3,4,21,24,24));
        static readonly Track death = new(86,
            new(0,23,29,32,35), new(0,54,56,62,64),
            new(1,5,7,15,18), new(1,34,36,41,43), new(1,65,67,74,76),
            new(2,10,12,18,20), new(2,30,32,38,40), new(2,60,62,69,71),
            new(3,25,27,31,33), new(3,52,54,59,61));

        static Track Lookup(string clip)
        {
            const string prefix = "Antlion_guard_reference.002_skeleton_";
            if (clip.StartsWith(prefix, StringComparison.Ordinal)) clip = clip.Substring(prefix.Length);
            return clip switch
            {
                "idle" or "alertidle" or "bark" => hold,
                "a_walkS" or "a_walkSE" or "a_walkE" or "a_walkNE" or "a_walkN" or "a_walkNW" or "a_walkW" or "a_walkSW" => walk,
                "a_uprun1" => run,
                "pain" => pain,
                "shove" => shove,
                "roar" => roar,
                "charge_startfast" => startCharge,
                "charge_loop" => charge,
                "death01" => death,
                _ => null
            };
        }

        internal sealed class Driver
        {
            readonly Animator animator;
            readonly AntlionGuardFootIK[] legs;
            readonly Dictionary<AnimationClip, Track> tracks = new();
            readonly List<AnimatorClipInfo> clips = new(16);
            readonly Vector2[] weights = new Vector2[4];

            public static Driver Create(Animator animator, AntlionGuardFootIK[] legs)
            {
                if (!animator.runtimeAnimatorController) return null;
                var chains = animator.GetComponentsInChildren<ChainIKConstraint>();
                var bindings = new ChainIKConstraint[legs.Length];
                for (int i = 0; i < legs.Length; i++)
                {
                    foreach (var chain in chains)
                        if (chain.data.target && chain.data.target.parent == legs[i].transform)
                            bindings[i] = chain;
                    if (!bindings[i] || !bindings[i].data.tip || !bindings[i].data.root ||
                        !bindings[i].data.tip.IsChildOf(bindings[i].data.root)) return null;
                }
                return new Driver(animator, bindings, legs);
            }

            Driver(Animator animator, ChainIKConstraint[] bindings, AntlionGuardFootIK[] legs)
            {
                this.animator = animator;
                this.legs = legs;
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                {
                    tracks[clip] = Lookup(clip.name);
                    cycles[clip] = CycleTravel(clip.name) * HL2Props.HU;
                }
                for (int i = 0; i < legs.Length; i++)
                {
                    var leg = legs[i];
                    leg.tip = bindings[i].data.tip;
                    leg.foot = leg.tip.name.EndsWith("_ending", StringComparison.Ordinal) ? leg.tip.parent : leg.tip;
                    leg.knee = leg.foot.parent;
                    leg.hip = leg.knee.parent;
                    bindings[i].weight = 0;
                }
            }

            bool standing;
            Vector3 travel;
            int lastState, nextState;
            float lastTime, nextTime;

            // how far the model's movement blocks carry the body over one cycle, in units
            static Vector3 CycleTravel(string clip)
            {
                const string prefix = "Antlion_guard_reference.002_skeleton_";
                return (clip.StartsWith(prefix, StringComparison.Ordinal) ? clip.Substring(prefix.Length) : clip) switch
                {
                    "a_walkN" => new Vector3(0, 0, 120),
                    "a_walkS" => new Vector3(0, 0, -120),
                    "a_walkE" => new Vector3(120, 0, 0),
                    "a_walkW" => new Vector3(-120, 0, 0),
                    "a_walkNE" => new Vector3(84.85f, 0, 84.85f),
                    "a_walkNW" => new Vector3(-84.85f, 0, 84.85f),
                    "a_walkSE" => new Vector3(84.85f, 0, -84.85f),
                    "a_walkSW" => new Vector3(-84.85f, 0, -84.85f),
                    "a_uprun1" => new Vector3(0, 0, 133),
                    "charge_loop" => new Vector3(0, 0, 235.43f),
                    "charge_startfast" => new Vector3(0, 0, 63.6f),
                    _ => Vector3.zero
                };
            }

            readonly Dictionary<AnimationClip, Vector3> cycles = new();

            float Accumulate(AnimatorStateInfo state, float played)
            {
                float total = 0;
                foreach (var info in clips)
                {
                    if (info.weight <= .001f) continue;
                    total += info.weight;
                    tracks.TryGetValue(info.clip, out var track);
                    standing &= track == hold;
                    if (cycles.TryGetValue(info.clip, out var cycle)) travel += cycle * (info.weight * played);
                    for (int i = 0; i < legs.Length; i++)
                    {
                        Vector2 w = track?.Sample(i, state.normalizedTime, state.loop || info.clip.isLooping) ?? default;
                        weights[i].x += info.weight * w.x;
                        weights[i].y = Mathf.Min(weights[i].y, w.y);
                    }
                }
                return total;
            }

            public void Evaluate(float dt)
            {
                if (!animator.isActiveAndEnabled) return;
                for (int i = 0; i < weights.Length; i++) weights[i] = Vector2.up;
                standing = true;
                travel = Vector3.zero;
                animator.GetCurrentAnimatorClipInfo(0, clips);
                var state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash == nextState && state.fullPathHash != lastState) (lastState, lastTime) = (nextState, nextTime);
                float played = state.fullPathHash == lastState ? Mathf.Max(0, state.normalizedTime - lastTime) : 0;
                lastState = state.fullPathHash;
                lastTime = state.normalizedTime;
                float total = Accumulate(state, played);
                if (animator.IsInTransition(0))
                {
                    animator.GetNextAnimatorClipInfo(0, clips);
                    var next = animator.GetNextAnimatorStateInfo(0);
                    total += Accumulate(next, next.fullPathHash == nextState ? Mathf.Max(0, next.normalizedTime - nextTime) : 0);
                    nextState = next.fullPathHash;
                    nextTime = next.normalizedTime;
                }
                for (int i = 0; i < legs.Length; i++)
                {
                    Vector2 w = weights[i];
                    if (total > 0) w.x /= total;
                    else w = default;
                    legs[i].ApplyPose(dt, w, travel, standing && total > 0);
                }
            }
        }
    }
}
