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
using UnityEngine.Animations.Rigging;

namespace GPhys.Types.Objects
{
    public interface ILegIKHost
    {
        Transform LegRoot { get; }
        Animator LegAnimator { get; }
        bool LegIKSuspended { get; }
        bool UseContactCurves { get; }
        float LegGroundHeight { get; }
        float LegProbeCeiling { get; }
        LayerMask LegGroundMask { get; }
        bool IgnoreLegHit(Collider collider);
        void OnLegPlant(LegIK leg, Vector3 point, bool procedural);
        void OnLegLift(LegIK leg);
    }

    public struct LegTuning
    {
        public float probeUp, probeDown, footRadius, maxGroundAdjust;
        public float plantBlendSpeed, releaseBlendSpeed, groundAdjustSpeed;
        public float restepDistance, restepDuration, restepHeight, restepGap;
        public float maxPlantStretch;

        public static LegTuning Strider => new LegTuning
        {
            probeUp = 6f, probeDown = 40f, footRadius = 0f, maxGroundAdjust = 6f,
            plantBlendSpeed = 10f, releaseBlendSpeed = 5f, groundAdjustSpeed = 10f,
            restepDistance = 1.6f, restepDuration = 0.85f, restepHeight = 1.8f, restepGap = 0.1f,
            maxPlantStretch = 3.5f,
        };

        public static LegTuning Hunter(float sole) => new LegTuning
        {
            probeUp = 0.6f, probeDown = 4f, footRadius = sole, maxGroundAdjust = 0.3f,
            plantBlendSpeed = 16f, releaseBlendSpeed = 9f, groundAdjustSpeed = 14f,
            restepDistance = 0.28f, restepDuration = 0.22f, restepHeight = 0.18f, restepGap = 0.04f,
            maxPlantStretch = 0.3f,
        };

        // Every guard ikrule has a height of 36 units, the rest is sized for four legs that are over a metre from the hips.
        public static LegTuning AntlionGuard => new LegTuning
        {
            probeUp = 36 * HL2Props.HU, probeDown = 4f, footRadius = 0f, maxGroundAdjust = 36 * HL2Props.HU,
            plantBlendSpeed = 16f, releaseBlendSpeed = 9f, groundAdjustSpeed = 14f,
            restepDistance = 0.3f, restepDuration = 0.16f, restepHeight = 0.2f, restepGap = 0f,
            maxPlantStretch = 0.45f,
        };
    }

    //
    public class LegIK : MonoBehaviour
    {
        public enum LegMode
        {
            Auto,
            Animated,
            Frozen,
        }

        public ILegIKHost host;
        public MultiPositionConstraint follow;
        public Transform target;
        public string contactCurve;
        public LegIK[] group;

        public LegMode mode = LegMode.Auto;

        public float probeUp = 4f;
        public float probeDown = 40f;
        public float footRadius;
        public float maxGroundAdjust = 4f;

        public float plantBlendSpeed = 12f;
        public float releaseBlendSpeed = 6f;
        public float groundAdjustSpeed = 10f;

        public float restepDistance = 1f;
        public float restepDuration = 0.6f;
        public float restepHeight = 0.6f;
        public float restepGap = 0.05f;
        public float maxPlantStretch = 0f;

        public bool Planted { get; private set; }
        public bool Stepping { get; private set; }
        public float Contact { get; private set; }
        public float PlantBlend => plantBlend;
        public Vector3 LockPosition => lockPos;
        public Vector3 DesiredPosition { get; private set; }
        public Vector3 AnimatedPosition { get; private set; }
        public Vector3 GroundPoint { get; private set; }
        public bool HasGround { get; private set; }
        public float StepError { get; private set; }
        public float LastStepEndTime { get; private set; } = -100f;

        private Vector3 lockPos;
        private float plantBlend;
        private float smoothedAdjust;
        private bool adjustInitialised;

        private Vector3 stepFrom;
        private float stepT;

        private Vector3 frozenPos;

        private Vector3 overridePos;
        private float overrideWeight;
        private float overrideBlend;
        private float overrideSpeed = 8f;

        private bool settled;
        private bool overStretched;
        private int contactHash;

        private static readonly RaycastHit[] hits = new RaycastHit[16];

        public virtual void Bind(ILegIKHost legHost, string curve, LegIK[] legs)
            => Bind(legHost, curve, legs, true);

        protected void Bind(ILegIKHost legHost, string curve, LegIK[] legs, bool detachTarget)
        {
            host = legHost;
            contactCurve = curve;
            contactHash = string.IsNullOrEmpty(curve) ? 0 : Animator.StringToHash(curve);
            group = legs;
            if (!follow) follow = GetComponent<MultiPositionConstraint>();
            if (!target && transform.childCount > 0) target = transform.GetChild(0);
            if (follow) follow.weight = 1f;
            settled = false;
            adjustInitialised = false;
            if (detachTarget) Detach();
            hasAnimatedLocal = false;
            settleFrames = 0;
        }

        private void Detach()
        {
            if (!target || ikTarget)
                return;
            Transform root = host.LegRoot ? host.LegRoot : transform.root;
            bool found = false;
            ikTarget = new GameObject($"{root.name} {name} IK target").transform;
            ikTarget.SetPositionAndRotation(target.position, target.rotation);
            targetLocalRotation = Quaternion.Inverse(transform.rotation) * target.rotation;
            foreach (ChainIKConstraint ik in root.GetComponentsInChildren<ChainIKConstraint>(true))
                if (ik.data.target == target) { ik.data.target = ikTarget; found = true; }
            foreach (TwoBoneIKConstraint ik in root.GetComponentsInChildren<TwoBoneIKConstraint>(true))
                if (ik.data.target == target) { ik.data.target = ikTarget; found = true; }
            if (!found)
            {
                Destroy(ikTarget.gameObject);
                ikTarget = null;
                return;
            }
            RigBuilder rig = host.LegAnimator ? host.LegAnimator.GetComponent<RigBuilder>() : null;
            if (!rig) rig = root.GetComponentInChildren<RigBuilder>();
            if (rig && rig.isActiveAndEnabled) rig.Build();
        }

        private Transform ikTarget;
        private Quaternion targetLocalRotation = Quaternion.identity;
        private Vector3 animatedLocal;
        private bool hasAnimatedLocal;
        private int settleFrames;

        public Vector3 FootPosition => ikTarget ? ikTarget.position : target ? target.position : transform.position;

        protected virtual void LateUpdate()
        {
            if (host == null || host.LegRoot == null)
                return;
            animatedLocal = host.LegRoot.InverseTransformPoint(transform.position);
            hasAnimatedLocal = true;
            if (ikTarget && target)
                target.SetPositionAndRotation(ikTarget.position, ikTarget.rotation);
        }

        protected virtual void OnDestroy()
        {
            if (ikTarget) Destroy(ikTarget.gameObject);
        }

        public void Tune(LegTuning t)
        {
            probeUp = t.probeUp;
            probeDown = t.probeDown;
            footRadius = t.footRadius;
            maxGroundAdjust = t.maxGroundAdjust;
            plantBlendSpeed = t.plantBlendSpeed;
            releaseBlendSpeed = t.releaseBlendSpeed;
            groundAdjustSpeed = t.groundAdjustSpeed;
            restepDistance = t.restepDistance;
            restepDuration = t.restepDuration;
            restepHeight = t.restepHeight;
            restepGap = t.restepGap;
            maxPlantStretch = t.maxPlantStretch;
        }

        public bool Frozen => mode == LegMode.Frozen;

        public void Freeze()
        {
            frozenPos = FootPosition;
            mode = LegMode.Frozen;
        }

        public void Unfreeze()
        {
            if (mode == LegMode.Frozen)
            {
                lockPos = frozenPos;
                Planted = true;
                plantBlend = 1f;
                mode = LegMode.Auto;
            }
        }

        public void SetAnimated(bool animated)
        {
            if (animated)
            {
                mode = LegMode.Animated;
            }
            else if (mode == LegMode.Animated)
            {
                mode = LegMode.Auto;
                Planted = false;
                Stepping = false;
            }
        }

        public void SetOverride(Vector3 worldPosition, float weight, float speed = 8f)
        {
            overridePos = worldPosition;
            overrideWeight = Mathf.Clamp01(weight);
            overrideSpeed = speed;
        }

        public void ClearOverride(float speed = 4f)
        {
            overrideWeight = 0f;
            overrideSpeed = speed;
        }

        public bool OverrideActive => overrideBlend > 0.001f || overrideWeight > 0f;

        protected virtual void Update()
        {
            Solve(Time.deltaTime);
        }

        public void Solve(float dt) => Solve(dt, null, 0f, 0f);

        protected void Solve(float dt, Vector3? tip, float influence, float latch, Vector3 travel = default)
        {
            if (host == null || !target)
                return;

            if (follow && follow.weight < 1f)
                follow.weight = 1f;

            Vector3 animated = tip ?? (hasAnimatedLocal && host.LegRoot ? host.LegRoot.TransformPoint(animatedLocal) : transform.position);
            AnimatedPosition = animated;

            if (host.LegIKSuspended || mode == LegMode.Animated)
            {
                Contact = 0f;
                Planted = false;
                Stepping = false;
                plantBlend = 0f;
                settled = false;
                Apply(BlendOverride(animated, dt));
                return;
            }

            Vector3 swing = animated;
            HasGround = Probe(tip.HasValue ? animated + padOffset * plantBlend : animated, out Vector3 ground);
            if (HasGround)
            {
                GroundPoint = ground;
                float adjust = Mathf.Clamp(ground.y - host.LegGroundHeight, -maxGroundAdjust, maxGroundAdjust);
                smoothedAdjust = adjustInitialised ? Mathf.Lerp(smoothedAdjust, adjust, 1f - Mathf.Exp(-groundAdjustSpeed * dt)) : adjust;
                adjustInitialised = true;
            }
            swing.y += smoothedAdjust;
            Vector3 grounded = HasGround ? new Vector3(swing.x, Mathf.Max(swing.y, ground.y + footRadius), swing.z) : swing;

            if (mode == LegMode.Frozen)
            {
                Planted = true;
                Stepping = false;
                lockPos = frozenPos;
                plantBlend = 1f;
                Apply(BlendOverride(frozenPos, dt));
                return;
            }

            if (tip.HasValue)
            {
                Apply(BlendOverride(SolveSampled(animated, grounded, influence, latch, travel, dt), dt));
                return;
            }

            if (!settled)
            {
                if (!hasAnimatedLocal || ++settleFrames < 2)
                {
                    Apply(animated);
                    return;
                }
                settled = true;
                Plant(grounded, false, true);
                plantBlend = 1f;
            }

            Vector3 desired;
            if (host.UseContactCurves)
            {
                if (Stepping)
                {
                    Stepping = false;
                    LastStepEndTime = Time.time;
                }

                float contact = contactHash != 0 && host.LegAnimator ? host.LegAnimator.GetFloat(contactHash) : 1f;
                Contact = contact;
                if (contact < 0.5f)
                    overStretched = false;
                if (!Planted && contact > 0.5f && !overStretched)
                    Plant(grounded, false, false);
                else if (Planted && contact < 0.5f)
                    Lift();
                else if (Planted && maxPlantStretch > 0f && Vector3.Distance(lockPos, swing) > maxPlantStretch)
                {
                    overStretched = true;
                    Lift();
                }

                StepError = 0f;
                plantBlend = Mathf.MoveTowards(plantBlend, Planted ? 1f : 0f, (Planted ? plantBlendSpeed : releaseBlendSpeed) * dt);
                desired = Vector3.Lerp(swing, lockPos, plantBlend);
            }
            else
            {
                Contact = 1f;
                if (Stepping)
                {
                    stepT += dt / Mathf.Max(0.05f, restepDuration);
                    float t = Mathf.Clamp01(stepT);
                    float s = t * t * (3f - 2f * t);
                    desired = Vector3.Lerp(stepFrom, grounded, s) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * restepHeight);
                    plantBlend = 0f;
                    if (t >= 1f)
                    {
                        Stepping = false;
                        LastStepEndTime = Time.time;
                        Plant(grounded, true, false);
                        plantBlend = 1f;
                        desired = lockPos;
                    }
                }
                else
                {
                    Vector3 delta = grounded - (Planted ? lockPos : DesiredPosition);
                    delta.y *= 0.5f;
                    StepError = delta.magnitude;

                    bool needStep = !Planted ? StepError > restepDistance * 0.25f : StepError > restepDistance;
                    if (needStep && CanStartStep())
                    {
                        stepFrom = Planted ? Vector3.Lerp(swing, lockPos, plantBlend) : DesiredPosition;
                        if (Planted)
                            Lift();
                        Stepping = true;
                        stepT = 0f;
                        desired = stepFrom;
                    }
                    else if (!Planted && !needStep)
                    {
                        Plant(grounded, false, false);
                        plantBlend = Mathf.MoveTowards(plantBlend, 1f, plantBlendSpeed * dt);
                        desired = Vector3.Lerp(swing, lockPos, plantBlend);
                    }
                    else
                    {
                        plantBlend = Mathf.MoveTowards(plantBlend, Planted ? 1f : 0f, (Planted ? plantBlendSpeed : releaseBlendSpeed) * dt);
                        desired = Vector3.Lerp(swing, lockPos, plantBlend);
                    }
                }
            }

            Apply(BlendOverride(desired, dt));
        }

        // Source locks a footpad to the world and keeps the clip's own foot movement on top of it, so all the IK ever
        // fixes is the body covering more, less or different ground than the clip expected. travel is what it expected.
        // On its own that glues all four feet to the floor while a standing body turns, so a foot left behind takes a step.
        private Vector3 SolveSampled(Vector3 animated, Vector3 grounded, float influence, float latch, Vector3 travel, float dt)
        {
            Contact = influence;
            Vector3 adjusted = Vector3.Lerp(animated, grounded, influence);
            Vector3 drift = dt > 0f && settled ? (adjusted - lastAdjusted) / dt : Vector3.zero;
            drift.y = 0f;
            lastAdjusted = adjusted;

            if (Stepping)
            {
                stepT += dt / Mathf.Max(0.05f, restepDuration);
                float t = Mathf.Clamp01(stepT);
                float s = t * t * (3f - 2f * t);
                Vector3 lead = latch >= 1f ? Vector3.ClampMagnitude(drift * (restepDuration * 0.5f), restepDistance) : Vector3.zero;
                plantBlend = 0f;
                padOffset = Vector3.zero;
                if (t < 1f) return Vector3.Lerp(stepFrom, adjusted + lead, s) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * restepHeight);
                Stepping = false;
                LastStepEndTime = Time.time;
                if (latch < 1f) return adjusted;
                padOffset = lead;
                plantBlend = 1f;
                PlantPad(adjusted, true, false);
                return adjusted + lead;
            }

            if (Planted && latch <= 0f) Lift();
            if (!Planted && latch >= 1f) PlantPad(grounded, false, !settled);
            else if (Planted) pad -= travel;
            settled = true;
            plantBlend = Planted ? latch : Mathf.MoveTowards(plantBlend, 0f, releaseBlendSpeed * dt);
            if (Planted)
            {
                Vector3 padNow = host.LegRoot.TransformPoint(pad);
                // clips drift a bit even with the foot down. eat that, but let a claw that's still swinging in land
                Vector3 now = adjusted - padNow;
                now.y = adjusted.y;
                Vector3 creep = now - authored;
                authored = now;
                if (creep.magnitude < Mathf.Max(0.45f * travel.magnitude, travel == Vector3.zero ? restepDistance : 0f)) slack -= creep;
                padOffset = lockPos - padNow + slack;
                padOffset.y = slack.y;
                StepError = padOffset.magnitude;
                bool turning = drift.sqrMagnitude > 0.01f;
                if (StepInPlace && latch >= 1f && StepError > restepDistance * (turning ? 1f : 0.4f) && CanStartStep())
                {
                    stepFrom = adjusted + padOffset;
                    stepT = 0f;
                    Lift();
                    Stepping = true;
                    return stepFrom;
                }
                if (maxPlantStretch > 0f && StepError > maxPlantStretch)
                {
                    Vector3 limited = padOffset * (maxPlantStretch / StepError);
                    lockPos += limited - padOffset;
                    padOffset = limited;
                }
            }
            return adjusted + padOffset * plantBlend;
        }

        private void PlantPad(Vector3 foot, bool procedural, bool silent)
        {
            pad = host.LegRoot.InverseTransformPoint(foot);
            authored = new Vector3(0f, foot.y, 0f);
            slack = Vector3.zero;
            Plant(foot + padOffset * plantBlend, procedural, silent);
        }

        private Vector3 pad, padOffset, authored, slack;
        protected bool StepInPlace;
        private Vector3 lastAdjusted;

        protected virtual bool StepsWith(LegIK other) => false;

        private bool CanStartStep()
        {
            if (group == null)
                return true;
            for (int i = 0; i < group.Length; i++)
            {
                LegIK other = group[i];
                if (!other || other == this || StepsWith(other))
                    continue;
                if (other.Stepping)
                    return false;
                if (Time.time - other.LastStepEndTime < restepGap)
                    return false;
                if (other.mode == LegMode.Auto && other.StepError > StepError && other.StepError > other.restepDistance)
                    return false;
            }
            return true;
        }

        private void Plant(Vector3 point, bool procedural, bool silent)
        {
            lockPos = point;
            Planted = true;
            if (!silent)
                host.OnLegPlant(this, point, procedural);
        }

        private void Lift()
        {
            Planted = false;
            host.OnLegLift(this);
        }

        private Vector3 BlendOverride(Vector3 desired, float dt)
        {
            overrideBlend = Mathf.MoveTowards(overrideBlend, overrideWeight, overrideSpeed * dt);
            if (overrideBlend > 0f)
                desired = Vector3.Lerp(desired, overridePos, overrideBlend);
            return desired;
        }

        private void Apply(Vector3 world)
        {
            DesiredPosition = world;
            if (ikTarget)
            {
                ikTarget.SetPositionAndRotation(world, transform.rotation * targetLocalRotation);
                return;
            }
            Transform space = target.parent ? target.parent : transform;
            target.localPosition = space.InverseTransformPoint(world);
        }

        private bool Probe(Vector3 from, out Vector3 point)
        {
            point = from;
            float length = probeUp + probeDown;
            int count = Physics.RaycastNonAlloc(from + Vector3.up * probeUp, Vector3.down, hits, length, host.LegGroundMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            float ceiling = host.LegProbeCeiling;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.point.y > ceiling)
                    continue;
                if (host.IgnoreLegHit(hit.collider))
                    continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    point = hit.point;
                    found = true;
                }
            }
            return found;
        }
    }
}
