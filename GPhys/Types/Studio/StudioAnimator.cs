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

namespace GPhys.Types.Studio
{
    [DefaultExecutionOrder(-50)]
    public sealed class StudioAnimator : MonoBehaviour
    {
        public sealed class Layer
        {
            public int sequence;
            public float cycle, prevCycle, playbackRate = 1, weight = 1, blendIn = .2f, blendOut = .2f, killTime = -1;
            public bool autoKill = true, looping, finished;
            public bool manual;
            public int order;
            public float startTime;
            public float Weight;
        }

        internal struct Transition
        {
            public int sequence;
            public float cycle, rate, start, fade;
        }

        public StudioAnimLibrary Library { get; private set; }
        public StudioRig Rig { get; private set; }
        public StudioPose Pose { get; private set; }
        public float[] PoseParameters { get; private set; }
        public int Sequence { get; private set; } = -1;
        internal int SequenceRevision { get; private set; }
        public float Cycle;
        public float PlaybackRate = 1;
        public float StrideRate = 1;
        public bool SequenceFinished { get; private set; }
        public bool SequenceLooped { get; private set; }
        public bool Paused;
        public bool FootIK = true;
        // how much further than a person a foot can reach for the floor.
        public float FootReach = 1f;
        // eases a foot over whenever it would jump, like when it lets go of the ground.
        public bool SmoothFeet;
        public LayerMask GroundMask = Physics.DefaultRaycastLayers;
        public Func<Collider, bool> IgnoreGround;
        public event Action<StudioAnimLibrary.Event> AnimEvent;
        public event Action PoseBuilt;
        public readonly List<Layer> Layers = new List<Layer>();
        internal readonly List<Layer> ReplicaLayers = new List<Layer>();
        internal float ReplicaUntil, ReplicaRate;
        internal bool HasReplicaPose => Time.unscaledTime < ReplicaUntil;

        Transform[] map;
        Vector3[] pos;
        Quaternion[] q;
        internal float AnimationTime => time;
        internal readonly List<Transition> transitions = new List<Transition>();
        float time;
        float lastDelta;
        StudioFootIK feet;
        internal Transform[] LegBones => feet.Bones;
        internal Quaternion[] ReplicaLegs;

        public void Init(StudioAnimLibrary library, StudioRig rig)
        {
            Library = library;
            Rig = rig;
            PoseParameters = new float[library.PoseParams.Length];
            for (int i = 0; i < PoseParameters.Length; i++) PoseParameters[i] = library.PoseToControl(i, 0);
            Pose = new StudioPose(library, PoseParameters);
            map = new Transform[library.Bones.Length];
            for (int i = 0; i < map.Length; i++) map[i] = rig.Bone(library.Bones[i].name);
            pos = new Vector3[library.Bones.Length];
            q = new Quaternion[library.Bones.Length];
            feet = new StudioFootIK(this);
        }

        public StudioAnimLibrary.Sequence Current => Sequence >= 0 ? Library.Sequences[Sequence] : null;


        public int LookupPoseParameter(string name) => Library.LookupPoseParameter(name);

        public float SetPoseParameter(int index, float value)
        {
            if (index < 0 || index >= PoseParameters.Length) return value;
            PoseParameters[index] = Library.PoseToControl(index, value);
            return Library.ControlToPose(index, PoseParameters[index]);
        }

        public float SetPoseParameter(string name, float value) => SetPoseParameter(LookupPoseParameter(name), value);

        public float GetPoseParameter(int index) =>
            index < 0 || index >= PoseParameters.Length ? 0 : Library.ControlToPose(index, PoseParameters[index]);

        public float GetPoseParameter(string name) => GetPoseParameter(LookupPoseParameter(name));


        public int LookupSequence(string name) => Library.LookupSequence(name);
        public int SelectWeightedSequence(string activity) => Library.SelectWeightedSequence(activity, Sequence);

        public float SequenceDuration(int sequence) =>
            sequence < 0 ? 0 : Library.Duration(Library.Sequences[sequence], PoseParameters);

        public float SequenceDuration() => SequenceDuration(Sequence);

        public float GroundSpeed(int sequence) =>
            sequence < 0 ? 0 : Library.GroundSpeed(Library.Sequences[sequence], PoseParameters);

        public float GroundSpeed() => GroundSpeed(Sequence) * PlaybackRate;

        public bool IsLooping(int sequence) =>
            sequence >= 0 && (Library.Sequences[sequence].flags & StudioAnimLibrary.Looping) != 0;

        public void SetSequence(int sequence, bool restart = false)
        {
            if (sequence < 0 || sequence >= Library.Sequences.Length) return;
            if (sequence == Sequence && !restart) return;
            if (Sequence >= 0)
            {
                var next = Library.Sequences[sequence];
                float fade = (next.flags & StudioAnimLibrary.Snap) != 0 ? 0 : next.fadeIn > 0 ? next.fadeIn : .2f;
                if (fade > 0)
                {
                    transitions.Add(new Transition { sequence = Sequence, cycle = Cycle, rate = PlaybackRate, start = time, fade = fade });
                    if (transitions.Count > 4) transitions.RemoveAt(0);
                }
                else transitions.Clear();
            }
            Sequence = sequence;
            SequenceRevision++;
            StrideRate = 1;
            Cycle = 0;
            SequenceFinished = SequenceLooped = false;
            feet.Reset();
        }

        public bool SetSequence(string name, bool restart = false)
        {
            int s = LookupSequence(name);
            if (s < 0) return false;
            SetSequence(s, restart);
            return true;
        }

        public bool SetActivity(string activity, bool restart = false)
        {
            if (!restart && Sequence >= 0 && string.Equals(Current.activity, activity, StringComparison.OrdinalIgnoreCase)) return true;
            int s = SelectWeightedSequence(activity);
            if (s < 0) return false;
            SetSequence(s, restart || s == Sequence);
            return true;
        }


        public Layer AddGesture(int sequence, bool autoKill = true, float blendIn = .2f, float blendOut = .2f, int order = 0)
        {
            if (sequence < 0) return null;
            var layer = new Layer { sequence = sequence, autoKill = autoKill, blendIn = blendIn, blendOut = blendOut, order = order,
                looping = IsLooping(sequence), startTime = time };
            Layers.Add(layer);
            Layers.Sort((a, b) => a.order.CompareTo(b.order));
            return layer;
        }

        public Layer AddGesture(string nameOrActivity, bool autoKill = true)
        {
            int s = LookupSequence(nameOrActivity);
            if (s < 0) s = Library.SelectWeightedSequence(nameOrActivity);
            return AddGesture(s, autoKill);
        }

        public bool IsPlayingGesture(int sequence) => Layers.Exists(l => l.sequence == sequence && !l.finished);

        public void RemoveGesture(int sequence)
        {
            foreach (var l in Layers)
                if (l.sequence == sequence && l.killTime < 0) l.killTime = time;
        }

        public void RemoveAllGestures() => Layers.Clear();


        void Advance(float dt)
        {
            time += dt;
            lastDelta = dt;
            if (Sequence < 0) return;
            var s = Current;
            float prev = Cycle;
            float cps = Library.CyclesPerSecond(s, PoseParameters);
            Cycle += dt * cps * (HasReplicaPose ? ReplicaRate : PlaybackRate * StrideRate);
            SequenceLooped = false;
            if (Cycle >= 1 || Cycle < 0)
            {
                if ((s.flags & StudioAnimLibrary.Looping) != 0)
                {
                    Cycle -= Mathf.Floor(Cycle);
                    SequenceLooped = true;
                }
                else
                {
                    Cycle = Mathf.Clamp01(Cycle);
                    SequenceFinished = true;
                }
            }
            Fire(s, prev, Cycle, SequenceLooped);

            for (int i = Layers.Count - 1; i >= 0; i--)
            {
                var l = Layers[i];
                var ls = Library.Sequences[l.sequence];
                if (l.manual)
                {
                    // somebody else moves the needle, but the events under it still count.
                    if (l.cycle != l.prevCycle) Fire(ls, l.prevCycle, l.cycle, l.looping && l.cycle < l.prevCycle);
                    l.prevCycle = l.cycle;
                    continue;
                }
                l.prevCycle = l.cycle;
                l.cycle += dt * Library.CyclesPerSecond(ls, PoseParameters) * l.playbackRate;
                bool wrapped = false;
                if (l.cycle >= 1)
                {
                    if (l.looping) { l.cycle -= Mathf.Floor(l.cycle); wrapped = true; }
                    else { l.cycle = 1; l.finished = true; }
                }
                Fire(ls, l.prevCycle, l.cycle, wrapped);
                float age = time - l.startTime;
                float w = l.blendIn > 0 ? Mathf.Clamp01(age / l.blendIn) : 1;
                if (!l.looping && l.blendOut > 0)
                {
                    float duration = Library.Duration(ls, PoseParameters);
                    if (duration > 0) w = Mathf.Min(w, Mathf.Clamp01((1 - l.cycle) * duration / l.blendOut));
                }
                if (l.killTime >= 0) w = Mathf.Min(w, 1 - Mathf.Clamp01((time - l.killTime) / Mathf.Max(.01f, l.blendOut)));
                l.Weight = Mathf.Clamp01(w * l.weight);
                if ((l.finished && l.autoKill) || (l.killTime >= 0 && time - l.killTime >= l.blendOut)) Layers.RemoveAt(i);
            }
            for (int i = transitions.Count - 1; i >= 0; i--)
            {
                var t = transitions[i];
                if (time - t.start >= t.fade) { transitions.RemoveRange(0, i + 1); break; }
                var ts = Library.Sequences[t.sequence];
                t.cycle += dt * Library.CyclesPerSecond(ts, PoseParameters) * t.rate;
                if ((ts.flags & StudioAnimLibrary.Looping) != 0) t.cycle -= Mathf.Floor(t.cycle);
                else t.cycle = Mathf.Clamp01(t.cycle);
                transitions[i] = t;
            }
        }

        void Fire(StudioAnimLibrary.Sequence s, float prev, float cur, bool wrapped)
        {
            if (AnimEvent == null || s.events.Length == 0) return;
            foreach (var e in s.events)
            {
                bool hit = wrapped ? e.cycle > prev || e.cycle <= cur : e.cycle > prev && e.cycle <= cur;
                if (prev == 0 && cur > 0 && e.cycle == 0) hit = true;
                if (hit) AnimEvent(e);
            }
        }


        public void BuildPose()
        {
            if (Library == null) return;
            Pose.InitPose(pos, q);
            for (int i = 0; i < transitions.Count; i++)
            {
                var t = transitions[i];
                float w = i == 0 ? 1 : Mathf.Clamp01((time - transitions[i - 1].start) / Mathf.Max(.001f, transitions[i - 1].fade));
                Pose.AccumulatePose(pos, q, t.sequence, t.cycle, w, time);
            }
            if (Sequence >= 0)
            {
                var last = transitions.Count > 0 ? transitions[transitions.Count - 1] : default;
                float w = transitions.Count == 0 ? 1 : Mathf.Clamp01((time - last.start) / Mathf.Max(.001f, last.fade));
                Pose.AccumulatePose(pos, q, Sequence, Cycle, w, time);
            }
            foreach (var l in HasReplicaPose ? ReplicaLayers : Layers)
                if (l.Weight > 0) Pose.AccumulatePose(pos, q, l.sequence, l.cycle, l.Weight, time);
            Pose.CalcAutoplaySequences(pos, q, time);
            for (int i = 0; i < map.Length; i++)
            {
                var t = map[i];
                if (!t) continue;
                t.localPosition = pos[i];
                t.localRotation = q[i];
            }
            Rig.SolveProceduralBones();
            if (HasReplicaPose && ReplicaLegs != null)
            {
                for (int i = 0; i < ReplicaLegs.Length; i++)
                    LegBones[i].localRotation = ReplicaLegs[i];
            }
            else if (FootIK && Sequence >= 0) feet.Solve(Current, Cycle, lastDelta);
            PoseBuilt?.Invoke();
        }

        public void Tick(float dt)
        {
            if (!Paused) Advance(dt);
            BuildPose();
        }

        bool manual;
        public bool ManualUpdate { get => manual; set => manual = value; }

        void LateUpdate()
        {
            if (manual || Library == null) return;
            Tick(Time.deltaTime);
        }

        public bool SequenceMovement(float from, float to, out Vector3 delta, out float yaw)
        {
            delta = Vector3.zero; yaw = 0;
            return Sequence >= 0 && Library.SeqMovement(Current, from, to, PoseParameters, out delta, out yaw);
        }

        public float IKRuleWeight(StudioAnimLibrary.IKRule rule, float cycle)
        {
            if (rule.end > 1 && cycle < rule.start) cycle += 1;
            if (cycle < rule.start) return 0;
            float value;
            if (cycle < rule.peak) value = (cycle - rule.start) / (rule.peak - rule.start);
            else if (cycle < rule.tail) return 1;
            else if (cycle < rule.end) value = 1 - (cycle - rule.tail) / (rule.end - rule.tail);
            else return 0;
            return StudioMath.SimpleSpline(value);
        }
    }

    public sealed class StudioFootIK
    {
        readonly StudioAnimator owner;
        readonly Foot[] feet;
        internal readonly Transform[] Bones;
        readonly int[] animsBuf = new int[4];
        readonly float[] weightsBuf = new float[4];

        const float IdleReleaseInterval = 2.5f;
        const float IdleRestTime = .5f;
        const float IdleReleaseRamp = .25f;
        const float IdleReleaseDecay = .5f;
        const float IdleTurnRelease = 24f;

        sealed class Foot
        {
            public int chain;
            public Transform thigh, knee, foot;
            public bool latched;
            public Vector3 latch;
            public Quaternion latchRot;
            public float weight;
            public float release;
            public float idleTime;
            public float idleRest;
            public Vector3 moved, ease;
            public Quaternion turned = Quaternion.identity;
        }

        public StudioFootIK(StudioAnimator animator)
        {
            owner = animator;
            var list = new List<Foot>();
            var lib = animator.Library;
            for (int c = 0; c < lib.IKChains.Length; c++)
            {
                var chain = lib.IKChains[c];
                if (!chain.name.EndsWith("foot", StringComparison.OrdinalIgnoreCase) || chain.links.Length < 3) continue;
                var f = new Foot
                {
                    chain = c,
                    thigh = animator.Rig.Bone(lib.Bones[chain.links[0]].name),
                    knee = animator.Rig.Bone(lib.Bones[chain.links[1]].name),
                    foot = animator.Rig.Bone(lib.Bones[chain.links[2]].name),
                };
                if (f.thigh && f.knee && f.foot) list.Add(f);
            }
            feet = list.ToArray();
            Bones = new Transform[feet.Length * 3];
            for (int i = 0; i < feet.Length; i++)
            {
                Bones[3 * i] = feet[i].thigh;
                Bones[3 * i + 1] = feet[i].knee;
                Bones[3 * i + 2] = feet[i].foot;
            }
        }

        public void Reset()
        {
            foreach (var f in feet)
            {
                f.latched = false;
                f.release = 0f;
                f.idleTime = 0f;
                f.idleRest = 0f;
            }
        }

        public void Solve(StudioAnimLibrary.Sequence s, float cycle, float dt)
        {
            var lib = owner.Library;
            lib.SeqAnims(s, owner.PoseParameters, animsBuf, weightsBuf);
            int dominant = 0;
            for (int i = 1; i < 4; i++) if (weightsBuf[i] > weightsBuf[dominant]) dominant = i;
            var anim = lib.Anims[animsBuf[dominant]];
            var root = owner.transform;
            float step = Mathf.Clamp(dt, 0f, .1f);
            bool idle = (s.flags & StudioAnimLibrary.Looping) != 0 && owner.GroundSpeed(s.index) < .01f;
            foreach (var f in feet)
            {
                float w = 0;
                bool hasRule = false;
                foreach (var rule in anim.ikRules)
                {
                    if (rule.chain != f.chain || rule.type != 3) continue;
                    hasRule = true;
                    w = Mathf.Max(w, owner.IKRuleWeight(rule, cycle));
                }
                if (!hasRule && idle) w = 1;
                f.weight = w;
                Vector3 animated = f.foot.position;
                Quaternion animatedRot = f.foot.rotation;
                if (w <= 0)
                {
                    f.latched = false;
                    f.release = 0f;
                    f.idleTime = f.idleRest = 0f;
                    if (owner.SmoothFeet) Ease(f, animated, animatedRot, animated, animatedRot, step);
                    continue;
                }
                Vector3 target = animated;
                float reach = owner.FootReach;
                Vector3 origin = animated + root.up * (.45f * reach);
                if (Physics.Raycast(origin, -root.up, out var hit, 1.1f * reach, owner.GroundMask, QueryTriggerInteraction.Ignore) &&
                    (owner.IgnoreGround == null || !owner.IgnoreGround(hit.collider)))
                {
                    float floorAbove = Vector3.Dot(hit.point - root.position, root.up);
                    target += root.up * floorAbove;
                }
                if (idle)
                {
                    if (f.idleRest > 0f)
                    {
                        f.idleRest = Mathf.Max(0f, f.idleRest - step);
                        f.release = Mathf.MoveTowards(f.release, 1f, step / IdleReleaseRamp);
                        if (f.release >= .999f) { f.latched = false; f.idleTime = 0f; }
                    }
                    else if (f.latched)
                    {
                        f.idleTime += step;
                        bool over = FootOverextended(f) || Quaternion.Angle(f.latchRot, animatedRot) > IdleTurnRelease ||
                            new Vector2(f.latch.x - animated.x, f.latch.z - animated.z).sqrMagnitude > .09f * reach * reach;
                        bool due = f.idleTime >= IdleReleaseInterval;
                        if (over || due)
                        {
                            f.idleRest = IdleRestTime;
                            f.idleTime = 0f;
                            f.release = Mathf.MoveTowards(f.release, 1f, step / IdleReleaseRamp);
                            if (f.release >= .999f) f.latched = false;
                        }
                        else f.release = Mathf.MoveTowards(f.release, 0f, step / IdleReleaseDecay);
                    }
                    else
                    {
                        f.release = Mathf.MoveTowards(f.release, 0f, step / IdleReleaseDecay);
                        if (f.release <= .001f && w >= .999f && f.idleRest <= 0f)
                        {
                            f.latched = true;
                            f.latch = target;
                            f.latchRot = animatedRot;
                            f.idleTime = 0f;
                        }
                    }
                    Quaternion footRot = animatedRot;
                    if (f.latched)
                    {
                        float k = 1f - f.release;
                        target = Vector3.Lerp(target, new Vector3(f.latch.x, target.y, f.latch.z), k);
                        footRot = Quaternion.Slerp(animatedRot, f.latchRot, k);
                    }
                    if (owner.SmoothFeet) Ease(f, animated, animatedRot, target, footRot, step);
                    else TwoBone(f, target, footRot);
                    continue;
                }
                if (w >= .999f)
                {
                    if (!f.latched) { f.latched = true; f.latch = target; f.latchRot = animatedRot; }
                    target = new Vector3(f.latch.x, target.y, f.latch.z);
                    if ((f.latch - animated).sqrMagnitude > .09f * reach * reach) f.latched = false;
                }
                else f.latched = false;
                f.release = f.idleTime = f.idleRest = 0f;
                target = Vector3.Lerp(animated, target, w);
                if (owner.SmoothFeet) Ease(f, animated, animatedRot, target, animatedRot, step);
                else TwoBone(f, target, animatedRot);
            }
        }

        const float FootJump = 4f;
        const float FootEase = 25f;

        // a planted foot stays exactly where it is. only the part of a move that is too quick for a foot gets spread out over the next frames.
        static void Ease(Foot f, Vector3 animated, Quaternion animatedRot, Vector3 target, Quaternion footRot, float dt)
        {
            Vector3 move = target - animated, change = move - f.moved;
            f.moved = move;
            f.ease -= change - Vector3.ClampMagnitude(change, FootJump * dt);
            float fade = Mathf.Exp(-FootEase * dt);
            f.ease *= fade;
            f.turned = Quaternion.Slerp(footRot * Quaternion.Inverse(animatedRot), f.turned, fade);
            if ((move + f.ease).sqrMagnitude < 1e-8f && Quaternion.Angle(f.turned, Quaternion.identity) < .05f) return;
            TwoBone(f, target + f.ease, f.turned * animatedRot);
        }

        static bool FootOverextended(Foot f)
        {
            float l1 = (f.knee.position - f.thigh.position).magnitude;
            float l2 = (f.foot.position - f.knee.position).magnitude;
            float reach = (f.latch - f.thigh.position).magnitude;
            return reach > (l1 + l2) * .99f || reach < Mathf.Abs(l1 - l2) * 1.05f;
        }

        static void TwoBone(Foot f, Vector3 target, Quaternion footRot)
        {
            Vector3 a = f.thigh.position, b = f.knee.position, c = f.foot.position;
            float l1 = (b - a).magnitude, l2 = (c - b).magnitude;
            Vector3 toTarget = target - a;
            float d = Mathf.Clamp(toTarget.magnitude, Mathf.Max(Mathf.Abs(l1 - l2) * 1.15f, Mathf.Min(l1, l2) * .15f), (l1 + l2) * .9999f);
            if (toTarget.sqrMagnitude < 1e-8f) return;
            Vector3 dir = toTarget.normalized;
            Vector3 half = (c - a) * (l1 / Mathf.Max(1e-5f, (c - a).magnitude));
            Vector3 kneeDir = Vector3.ProjectOnPlane(b - a - half, dir);
            if (kneeDir.sqrMagnitude < 1e-8f) kneeDir = Vector3.ProjectOnPlane(f.knee.forward, dir);
            kneeDir.Normalize();
            float x = (d * d + l1 * l1 - l2 * l2) / (2 * d);
            float y = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x));
            Vector3 knee = a + dir * x + kneeDir * y;
            Vector3 foot = a + dir * d;
            f.thigh.rotation = Quaternion.FromToRotation(b - a, knee - a) * f.thigh.rotation;
            f.knee.rotation = Quaternion.FromToRotation(f.foot.position - f.knee.position, foot - knee) * f.knee.rotation;
            f.foot.rotation = footRot;
        }
    }
}
