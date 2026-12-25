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

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceJointBreak : MonoBehaviour
    {
        private readonly List<KeyValuePair<SourceEntityIO, SourceEntityIO.Actor>> bindings = new();

        internal void Bind(SourceEntityIO owner, SourceEntityIO.Actor target)
        {
            foreach (var pair in bindings)
                if (pair.Key == owner && pair.Value == target) return;
            bindings.Add(new KeyValuePair<SourceEntityIO, SourceEntityIO.Actor>(owner, target));
        }

        private void OnJointBreak(float breakForce)
        {
            var current = bindings.ToArray();
            bool matched = false;
            foreach (var pair in current)
            {
                if (pair.Value == null || pair.Value.Removed) continue;
                var constraint = pair.Value.Constraint;
                if (constraint == null || constraint.Broken || constraint.Joint) continue;
                matched = true;
                if (pair.Key) pair.Key.JointBroke(pair.Value);
            }
            if (matched) return;
            foreach (var pair in current)
            {
                if (pair.Value == null || pair.Value.Removed) continue;
                var constraint = pair.Value.Constraint;
                if (constraint == null || constraint.Broken) continue;
                if (pair.Key) pair.Key.JointBroke(pair.Value);
                return;
            }
        }

        internal void SimulateBreak(float breakForce) => OnJointBreak(breakForce);
    }

    internal sealed partial class SourceEntityIO
    {
        // server/physconstraint.cpp:29-36 spawn flags
        private const uint ConstraintDisableCollision = 1, LengthRigid = 2, ConstraintStartInactive = 4, RagdollFreeMovement = 2,
            ConstraintNoConnect = 0x10;

        internal sealed class ConstraintFx
        {
            internal string Kind = "", Attach1 = "", Attach2 = "", System = "", Sound = "";
            internal uint Flags;
            internal float ForceLimit, TorqueLimit, HingeFriction, AddLength, MinLength, TotalLength;
            internal Vector3 Low, High;
            internal Vector3 SlideAxis;
            internal int Iterations, Members;
            internal bool Waiting, Broken, Active, RemovedFired, Init;
            internal float RetryAt;
            internal float Scale1 = 1f, Scale2 = 1f;
            internal Vector3? Anchor1, Anchor2;
            internal Joint Joint;
            internal HingeJoint Hinge;
            internal ConfigurableJoint Configurable;
            internal Rigidbody Host;
        }

        private readonly List<Actor> constraintActors = new();

        // server/physconstraint.cpp:384-407, 874-895, 1174-1190, 1421-1484, 1552-1560
        private void BindConstraint(Actor actor)
        {
            string kind = actor.Entity.Kind;
            var keys = actor.Entity.Keys;
            var constraint = new ConstraintFx { Kind = kind, Flags = actor.Entity.SpawnFlags };
            actor.Constraint = constraint;
            if (kind == "phys_constraintsystem")
            {
                constraint.Iterations = (int)keys.Number("additionaliterations");
                return;
            }
            constraint.Attach1 = keys.Get("attach1");
            constraint.Attach2 = keys.Get("attach2");
            constraint.System = keys.Get("constraintsystem");
            constraint.Sound = keys.Get("breaksound");
            constraint.ForceLimit = keys.Number("forcelimit");
            constraint.TorqueLimit = keys.Number("torquelimit");
            constraint.HingeFriction = keys.Number("hingefriction");
            constraint.AddLength = keys.Number("addlength");
            constraint.MinLength = keys.Number("minlength");
            constraint.Low = new Vector3(keys.Number("xmin"), keys.Number("ymin"), keys.Number("zmin"));
            constraint.High = new Vector3(keys.Number("xmax"), keys.Number("ymax"), keys.Number("zmax"));
            constraintActors.Add(actor);
            // physconstraint.cpp:606-616: SF_CONSTRAINT_NO_CONNECT_UNTIL_ACTIVATED waits for TurnOn.
            if ((constraint.Flags & ConstraintNoConnect) == 0) ActivateConstraint(actor);
        }

        private Rigidbody ConstraintBody(string name, out bool missing, out float scale, out Vector3? anchor)
        {
            missing = false;
            scale = 1f;
            anchor = null;
            if (name.Length == 0) return null;
            // physconstraint.cpp:478-524. the last anchor with that name wins over any other entity.
            for (int i = actors.Count - 1; i >= 0; i--)
            {
                var pin = actors[i];
                if (pin.Entity.Kind != "info_constraint_anchor" || pin.Removed || pin.TemplateOnly || !pin.Object ||
                    !Match(name, pin.Entity.Keys.Get("targetname"))) continue;
                string parent = pin.Entity.Keys.Get("parentname");
                int comma = parent.IndexOf(',');
                if (comma >= 0) SetParentAttachment(pin, parent[(comma + 1)..].Trim(), false);
                var held = pin.Object.transform.parent ? pin.Object.transform.parent.GetComponentInParent<Rigidbody>() : null;
                if (!held) break;
                scale = Mathf.Max(.001f, pin.Entity.Keys.Number("massScale", 1f));
                anchor = pin.Object.transform.position;
                return held;
            }
            var found = Find(name);
            if (found?.Object == null)
            {
                missing = true;
                return null;
            }
            var body = found.Object.GetComponentInParent<Rigidbody>();
            if (!body) body = found.Object.GetComponentInChildren<Rigidbody>();
            if (!body) missing = true;
            return body;
        }

        // physconstraint.cpp:483-660 CPhysConstraint::ActivateConstraint and GetConstraintObjects
        private void ActivateConstraint(Actor actor)
        {
            var constraint = actor.Constraint;
            if (constraint == null || constraint.Init || constraint.Broken || constraint.RemovedFired || !actor.Object) return;
            string kind = actor.Entity.Kind;
            if (kind == "phys_constraintsystem") return;
            var first = ConstraintBody(constraint.Attach1, out bool miss1, out constraint.Scale1, out constraint.Anchor1);
            var second = ConstraintBody(constraint.Attach2, out bool miss2, out constraint.Scale2, out constraint.Anchor2);
            if (miss1 || miss2)
            {
                if (!constraint.Waiting)
                {
                    constraint.Waiting = true;
                    constraint.RetryAt = Time.time + 1f;
                }
                else if (Time.time >= constraint.RetryAt)
                {
                    constraint.Broken = true;
                    RemoveActor(actor, null);
                }
                return;
            }
            constraint.Waiting = false;
            if ((first == null && second == null) || first != null && first == second)
            {
                // physconstraint.cpp:671-677: two static or missing objects make the constraint remove itself.
                constraint.Broken = true;
                RemoveActor(actor, null);
                return;
            }
            if ((constraint.Flags & ConstraintStartInactive) != 0)
            {
                constraint.Init = true;
                constraint.Active = false;
                return;
            }
            Rigidbody host = second ?? first;
            Rigidbody other = first != null && second != null ? first : null;
            Vector3 point = actor.Object.transform.position;
            var keys = actor.Entity.Keys;
            Quaternion settled = host.transform.rotation;
            Vector3 rested = host.transform.position;
            Joint joint;
            switch (kind)
            {
                case "phys_hinge":
                {
                    var hinge = host.gameObject.AddComponent<HingeJoint>();
                    hinge.connectedBody = other;
                    hinge.autoConfigureConnectedAnchor = false;
                    hinge.anchor = host.transform.InverseTransformPoint(point);
                    hinge.connectedAnchor = other ? other.transform.InverseTransformPoint(point) : point;
                    // physconstraint.cpp:907. the key is a point on the axis, not a direction. every hinge in the game says so.
                    Vector3 axis = keys.TryGetVector("hingeaxis", out var axisKey) ? SnapToAxis(SourceBsp.Direction(axisKey - actor.Entity.Origin)) : Vector3.zero;
                    if (axis == Vector3.zero) axis = Vector3.up;
                    hinge.axis = host.transform.InverseTransformDirection(axis);
                    hinge.useLimits = false;
                    constraint.Hinge = hinge;
                    Rust(constraint);
                    joint = hinge;
                    break;
                }
                case "phys_slideconstraint":
                {
                    var slide = host.gameObject.AddComponent<ConfigurableJoint>();
                    slide.connectedBody = other;
                    slide.autoConfigureConnectedAnchor = false;
                    slide.anchor = host.transform.InverseTransformPoint(point);
                    slide.connectedAnchor = other ? other.transform.InverseTransformPoint(point) : point;
                    Vector3 axis = keys.TryGetVector("slideaxis", out var slideEnd)
                        ? SourceBsp.World(slideEnd) - point : Vector3.zero;
                    axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : actor.Object.transform.forward;
                    Vector3 side = Vector3.Cross(axis, Vector3.up);
                    if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(axis, Vector3.right);
                    slide.axis = host.transform.InverseTransformDirection(axis);
                    slide.secondaryAxis = host.transform.InverseTransformDirection(side.normalized);
                    slide.xMotion = ConfigurableJointMotion.Free;
                    slide.yMotion = ConfigurableJointMotion.Locked;
                    slide.zMotion = ConfigurableJointMotion.Locked;
                    slide.angularXMotion = ConfigurableJointMotion.Locked;
                    slide.angularYMotion = ConfigurableJointMotion.Locked;
                    slide.angularZMotion = ConfigurableJointMotion.Locked;
                    constraint.Configurable = slide;
                    constraint.SlideAxis = axis;
                    joint = slide;
                    break;
                }
                case "phys_lengthconstraint":
                case "phys_pulleyconstraint":
                {
                    var rope = host.gameObject.AddComponent<SpringJoint>();
                    rope.connectedBody = other;
                    rope.autoConfigureConnectedAnchor = false;
                    Vector3 hostPoint = (host == second ? constraint.Anchor2 : constraint.Anchor1) ?? point;
                    Vector3 otherPoint = other ? constraint.Anchor1 ?? other.transform.position : point;
                    float total = Vector3.Distance(hostPoint, otherPoint) + constraint.AddLength * SourceBsp.Units;
                    constraint.TotalLength = total;
                    rope.anchor = host.transform.InverseTransformPoint(hostPoint);
                    rope.connectedAnchor = other ? other.transform.InverseTransformPoint(constraint.Anchor1 ?? point) : point;
                    rope.spring = 0f;
                    rope.damper = 0f;
                    rope.maxDistance = Mathf.Max(.001f, total);
                    rope.minDistance = (constraint.Flags & LengthRigid) != 0 ? total : Mathf.Max(0f, constraint.MinLength * SourceBsp.Units);
                    joint = rope;
                    break;
                }
                case "phys_ballsocket":
                {
                    var ball = host.gameObject.AddComponent<ConfigurableJoint>();
                    ball.connectedBody = other;
                    ball.autoConfigureConnectedAnchor = false;
                    ball.anchor = host.transform.InverseTransformPoint(point);
                    ball.connectedAnchor = other ? other.transform.InverseTransformPoint(point) : point;
                    ball.xMotion = ConfigurableJointMotion.Locked;
                    ball.yMotion = ConfigurableJointMotion.Locked;
                    ball.zMotion = ConfigurableJointMotion.Locked;
                    ball.angularXMotion = ConfigurableJointMotion.Free;
                    ball.angularYMotion = ConfigurableJointMotion.Free;
                    ball.angularZMotion = ConfigurableJointMotion.Free;
                    constraint.Configurable = ball;
                    joint = ball;
                    break;
                }
                case "phys_ragdollconstraint":
                {
                    if (!keys.TryGetBrushRotation(out var frame)) frame = Quaternion.identity;
                    Vector3 half = (constraint.High - constraint.Low) * .5f, middle = (constraint.High + constraint.Low) * .5f;
                    half = new Vector3(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z));
                    int widest = half.x >= half.y && half.x >= half.z ? 0 : half.y >= half.z ? 1 : 2, next = (widest + 1) % 3, last = (widest + 2) % 3;
                    Vector3 pin = host.transform.InverseTransformPoint(point);
                    if (middle != Vector3.zero)
                    {
                        // unity measures from wherever the two are when they shake hands, so they do that halfway and go back.
                        var lean = Quaternion.AngleAxis(-middle.z, Vector3.up) * Quaternion.AngleAxis(-middle.y, Vector3.forward) * Quaternion.AngleAxis(-middle.x, Vector3.right);
                        if (host == second) lean = Quaternion.Inverse(lean);
                        var turn = frame * lean * Quaternion.Inverse(frame);
                        host.transform.SetPositionAndRotation(point + turn * (rested - point), turn * settled);
                        Physics.SyncTransforms();
                    }
                    var ragdoll = host.gameObject.AddComponent<ConfigurableJoint>();
                    ragdoll.connectedBody = other;
                    ragdoll.autoConfigureConnectedAnchor = false;
                    ragdoll.anchor = pin;
                    ragdoll.connectedAnchor = other ? other.transform.InverseTransformPoint(point) : point;
                    ragdoll.axis = Quaternion.Inverse(settled) * (frame * SourceAxis(widest));
                    ragdoll.secondaryAxis = Quaternion.Inverse(settled) * (frame * SourceAxis(next));
                    ragdoll.xMotion = ragdoll.yMotion = ragdoll.zMotion =
                        (constraint.Flags & RagdollFreeMovement) != 0 ? ConfigurableJointMotion.Free : ConfigurableJointMotion.Locked;
                    ragdoll.angularXMotion = AngularLimit(half[widest]);
                    ragdoll.angularYMotion = AngularLimit(half[next]);
                    ragdoll.angularZMotion = AngularLimit(half[last]);
                    ragdoll.lowAngularXLimit = new SoftJointLimit { limit = -Mathf.Min(177f, half[widest]) };
                    ragdoll.highAngularXLimit = new SoftJointLimit { limit = Mathf.Min(177f, half[widest]) };
                    ragdoll.angularYLimit = new SoftJointLimit { limit = Mathf.Min(177f, half[next]) };
                    ragdoll.angularZLimit = new SoftJointLimit { limit = Mathf.Min(177f, half[last]) };
                    constraint.Configurable = ragdoll;
                    joint = ragdoll;
                    break;
                }
                default:
                {
                    var fixedJoint = host.gameObject.AddComponent<FixedJoint>();
                    fixedJoint.connectedBody = other;
                    fixedJoint.autoConfigureConnectedAnchor = false;
                    fixedJoint.anchor = host.transform.InverseTransformPoint(point);
                    fixedJoint.connectedAnchor = other ? other.transform.InverseTransformPoint(point) : point;
                    joint = fixedJoint;
                    break;
                }
            }
            // unity turns this off per joint, valve per pair. one no is a no, whatever a second constraint on them thinks.
            joint.enableCollision = (constraint.Flags & ConstraintDisableCollision) == 0;
            if (!joint.enableCollision && other)
                foreach (var mine in host.GetComponentsInChildren<Collider>())
                    foreach (var theirs in other.GetComponentsInChildren<Collider>())
                        if (mine != theirs) Physics.IgnoreCollision(mine, theirs);
            joint.breakForce = constraint.ForceLimit > 0f ? constraint.ForceLimit : Mathf.Infinity;
            joint.breakTorque = constraint.TorqueLimit > 0f ? constraint.TorqueLimit : Mathf.Infinity;
            if (other)
            {
                // vphysics scales mass, unity scales inverse mass. world constraints never get scaled.
                joint.massScale = 1f / constraint.Scale2;
                joint.connectedMassScale = 1f / constraint.Scale1;
            }
            if (host.transform.rotation != settled)
            {
                host.transform.SetPositionAndRotation(rested, settled);
                Physics.SyncTransforms();
            }
            constraint.Joint = joint;
            constraint.Host = host;
            var watcher = host.gameObject.GetComponent<SourceJointBreak>();
            if (!watcher) watcher = host.gameObject.AddComponent<SourceJointBreak>();
            watcher.Bind(this, actor);
            constraint.Init = true;
            constraint.Active = true;
            host.WakeUp();
            if (other) other.WakeUp();
            if (constraint.System.Length > 0)
            {
                var system = Find(constraint.System);
                if (system?.Constraint != null && system.Constraint.Kind == "phys_constraintsystem") system.Constraint.Members++;
            }
        }

        private static ConfigurableJointMotion AngularLimit(float half) => half < .005f ? ConfigurableJointMotion.Locked : ConfigurableJointMotion.Limited;

        private static Vector3 SourceAxis(int index) => index == 0 ? Vector3.right : index == 1 ? Vector3.forward : Vector3.up;

        // server/util.cpp:1316 UTIL_SnapDirectionToAxis. mappers don't aim that well.
        private static Vector3 SnapToAxis(Vector3 direction)
        {
            direction = direction.normalized;
            for (int i = 0; i < 3; i++)
                if (Mathf.Abs(direction[i]) > .998f) return SourceAxis(i == 0 ? 0 : i == 1 ? 2 : 1) * Mathf.Sign(direction[i]);
            return direction;
        }

        // rust is a motor that wants to stand still. valve's number is a thousand kg * unit^2 / s^2 each, and their gravity is 600.
        private static void Rust(ConstraintFx constraint)
        {
            if (!constraint.Hinge) return;
            float torque = Mathf.Max(0f, constraint.HingeFriction) * 1000f * SourceBsp.Units * Physics.gravity.magnitude / 600f;
            constraint.Hinge.motor = new JointMotor { targetVelocity = 0f, force = torque };
            constraint.Hinge.useMotor = torque > 0f;
        }

        // physconstraint.cpp:315-346 InputBreak, InputOnBreak, InputTurnOn, InputTurnOff
        private bool ConstraintInput(Actor actor, string input, string parameter)
        {
            var constraint = actor.Constraint;
            if (constraint == null || constraint.Kind == "phys_constraintsystem") return false;
            switch (input)
            {
                case "break":
                    if (constraint.Joint)
                    {
                        Destroy(constraint.Joint);
                        constraint.Joint = null;
                    }
                    ConstraintOnBreak(actor);
                    return true;
                case "constraintbroken":
                    ConstraintOnBreak(actor);
                    return true;
                case "turnon":
                    if (constraint.Broken || constraint.RemovedFired) return true;
                    if (!constraint.Joint)
                    {
                        constraint.Flags &= ~(ConstraintStartInactive | ConstraintNoConnect);
                        constraint.Waiting = false;
                        constraint.Init = false;
                        ActivateConstraint(actor);
                    }
                    if (constraint.Joint)
                    {
                        constraint.Active = true;
                        if (constraint.Host) constraint.Host.WakeUp();
                    }
                    return true;
                case "turnoff":
                    if (constraint.Joint)
                    {
                        Destroy(constraint.Joint);
                        constraint.Joint = null;
                    }
                    constraint.Active = false;
                    return true;
                case "setangularvelocity":
                    if (actor.Entity.Kind != "phys_hinge") return false;
                    if (constraint.Hinge && TryNumber(parameter, out float speed))
                    {
                        var motor = constraint.Hinge.motor;
                        motor.targetVelocity = speed;
                        motor.force = Mathf.Max(10f, Mathf.Abs(speed) * 100f);
                        constraint.Hinge.motor = motor;
                        constraint.Hinge.useMotor = Mathf.Abs(speed) > .001f;
                        if (!constraint.Hinge.useMotor) Rust(constraint);
                    }
                    return true;
                case "sethingefriction":
                    if (actor.Entity.Kind != "phys_hinge") return false;
                    if (TryNumber(parameter, out float friction))
                    {
                        constraint.HingeFriction = friction;
                        if (constraint.Hinge && constraint.Hinge.motor.targetVelocity == 0f) Rust(constraint);
                    }
                    return true;
                case "setvelocity":
                    if (actor.Entity.Kind != "phys_slideconstraint") return false;
                    if (TryNumber(parameter, out float velocity) && constraint.Host)
                        constraint.Host.linearVelocity = constraint.SlideAxis * velocity;
                    return true;
                default:
                    return false;
            }
        }

        // physconstraint.cpp:283-321 CPhysConstraint::OnBreak
        private void ConstraintOnBreak(Actor actor)
        {
            var constraint = actor.Constraint;
            if (constraint == null || constraint.RemovedFired) return;
            constraint.RemovedFired = true;
            constraint.Broken = true;
            constraint.Active = false;
            if (constraint.Joint)
            {
                Destroy(constraint.Joint);
                constraint.Joint = null;
            }
            var host = constraint.Host;
            if (constraint.Sound.Length > 0 && host)
            {
                var clip = loadSound?.Invoke(constraint.Sound);
                if (clip)
                {
                    var source = host.gameObject.GetComponent<AudioSource>();
                    if (!source) source = host.gameObject.AddComponent<AudioSource>();
                    source.spatialBlend = 0f;
                    source.PlayOneShot(clip);
                }
            }
            Fire(actor, "OnBreak", host ? host.gameObject : null, "", actor.Object);
            RemoveActor(actor, host ? host.gameObject : null);
        }

        internal void JointBroke(Actor actor) => ConstraintOnBreak(actor);

        // everybody has a body by now. waiting around any longer means pinning things where they fell.
        private void ConnectConstraints()
        {
            foreach (var actor in constraintActors.ToArray())
            {
                if (actor.Constraint is not { Waiting: true } constraint || actor.Removed || actor.TemplateOnly) continue;
                constraint.Waiting = false;
                ActivateConstraint(actor);
            }
        }

        internal void UpdateConstraints()
        {
            float now = Time.time;
            foreach (var actor in constraintActors)
            {
                var constraint = actor.Constraint;
                if (constraint == null || actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                if (constraint.Broken || constraint.RemovedFired || constraint.Init) continue;
                if ((constraint.Flags & ConstraintNoConnect) != 0) continue;
                if (constraint.Waiting && now < constraint.RetryAt) continue;
                ActivateConstraint(actor);
            }
        }
    }
}
