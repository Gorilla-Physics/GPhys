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
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private static Logic PhysicsLogic(string kind) => kind switch
        {
            "phys_ragdollmagnet" => new RagdollMagnet(),
            "phys_thruster" => new Thruster(),
            "phys_torque" => new Torque(),
            "phys_motor" => new Motor(),
            "phys_keepupright" => new KeepUpright(),
            "phys_spring" => new Spring(),
            "phys_convert" => new Convert(),
            "info_mass_center" => new MassCenter(),
            "physics_cannister" => new Cannister(),
            _ => null
        };

        // vphysics lets things spin at 3600 degrees a second. unity taps out at 400 unless you ask nicely.
        private const float MaxSpin = 3600f * Mathf.Deg2Rad;

        private static Vector3 AngularAcceleration(Rigidbody body, Vector3 torque)
        {
            var frame = body.rotation * body.inertiaTensorRotation;
            var local = Quaternion.Inverse(frame) * torque;
            var inertia = body.inertiaTensor;
            local.x = inertia.x > 0f ? local.x / inertia.x : 0f;
            local.y = inertia.y > 0f ? local.y / inertia.y : 0f;
            local.z = inertia.z > 0f ? local.z / inertia.z : 0f;
            return frame * local;
        }

        private Rigidbody PhysicsBody(string name)
        {
            var body = ConstraintBody(name, out _, out _, out _);
            if (body) body.maxAngularVelocity = Mathf.Max(body.maxAngularVelocity, MaxSpin);
            return body;
        }

        // server/CRagdollMagnet.cpp and basecombatcharacter.cpp:1596. it only cares at the moment somebody dies.
        internal sealed class RagdollMagnet : Logic
        {
            private const uint Bar = 2;
            private Vector3 far;
            private float radius, force;

            internal override void Spawn()
            {
                radius = Number("radius", 512f) * SourceBsp.Units;
                force = Number("force", 5000f) * SourceBsp.Units;
                far = Keys.TryGetVector("axis", out var axis) ? SourceBsp.World(axis) : Pose.position;
            }

            internal string Wanted => Keys.Get("target");

            internal float Distance(Vector3 point)
            {
                if (!HasFlag(Bar)) return Vector3.Distance(Pose.position, point);
                // the volume is a box between the two ends, and GetAxisVector points from the origin at the axis key.
                Vector3 from = Pose.position, along = far - from;
                float length = along.magnitude;
                if (length < 1e-4f) return float.MaxValue;
                along /= length;
                float at = Vector3.Dot(point - from, along);
                if (at < 0f || at > length) return float.MaxValue;
                Vector3 side = Vector3.Cross(along, Vector3.up);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                side.Normalize();
                Vector3 up = Vector3.Cross(side, along);
                return Mathf.Max(Mathf.Abs(Vector3.Dot(point - from, side)), Mathf.Abs(Vector3.Dot(point - from, up)));
            }

            internal Vector3 Pull(Vector3 point)
            {
                Vector3 goal = Pose.position;
                if (HasFlag(Bar))
                {
                    Vector3 along = far - goal;
                    float length = along.sqrMagnitude;
                    if (length > 1e-6f) goal += along * Mathf.Clamp01(Vector3.Dot(point - goal, along) / length);
                }
                return (goal - point).normalized * force;
            }
        }

        // SOLDIER shadows weigh 85 kilos and that is what the mappers tuned the force numbers with.
        private const float ShadowMass = 85f;

        internal RagdollMagnet BestMagnet(Actor npc, Vector3 center)
        {
            RagdollMagnet best = null;
            float closest = float.MaxValue;
            string name = npc.Entity.Keys.Get("targetname");
            foreach (var logic in logics)
            {
                if (logic is not RagdollMagnet { Alive: true } magnet || !magnet.Actor.Enabled) continue;
                if (magnet.Wanted.Length > 0)
                {
                    if (magnet.Wanted.Equals(name, StringComparison.OrdinalIgnoreCase)) return magnet;
                    continue;
                }
                float distance = magnet.Distance(center);
                if (distance >= closest || distance > magnet.Number("radius", 512f) * SourceBsp.Units) continue;
                closest = distance;
                best = magnet;
            }
            return best;
        }

        // a death while we were looking elsewhere eats the claim, so this gets hooked up once per npc.
        private void BindRagdollMagnets(Actor actor)
        {
            var npc = actor.Npc;
            if (!npc) return;
            npc.RagdollClaim += doll =>
            {
                if (!doll || actor.Removed) return;
                Vector3 center = npc.WorldSpaceCenter();
                var magnet = BestMagnet(actor, center);
                if (magnet != null) PullRagdoll(doll, magnet.Pull(center) / ShadowMass);
            };
        }

        internal static void PullRagdoll(GameObject doll, Vector3 change)
        {
            foreach (var part in doll.GetComponentsInChildren<Rigidbody>())
                if (!part.isKinematic) part.AddForce(change, ForceMode.VelocityChange);
        }

        // server/phys_controller.cpp:110-330 CPhysForce. the acceleration is worked out once when it switches on.
        internal abstract class PhysForce : Logic
        {
            protected const uint StartActive = 1, Linear = 2, Angular = 4, Local = 8, MassFree = 16, IgnorePosition = 32;
            protected Rigidbody Body;
            protected float Force;
            private Vector3 linear, angular;
            private float scale = 1f, offAt;
            internal bool On { get; private set; }

            internal override void Spawn() => Force = Number("force");

            internal override void Activate()
            {
                Body = Map.PhysicsBody(Keys.Get("attach1"));
                if (Body) Attached();
                if (HasFlag(StartActive)) ForceOn();
            }

            protected virtual void Attached() { }
            protected abstract void Setup(out Vector3 linear, out Vector3 angular);
            protected virtual bool Follows => HasFlag(Local);

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "activate": ForceOn(); return true;
                    case "deactivate": On = false; if (Body) Body.WakeUp(); return true;
                    case "scale":
                        if (!On) ForceOn();
                        if (TryNumber(parameter, out float value)) scale = value;
                        if (Body) Body.WakeUp();
                        return true;
                    default: return false;
                }
            }

            private void ForceOn()
            {
                if (On || !Body) return;
                scale = 1f;
                Setup(out linear, out angular);
                if (Follows)
                {
                    linear = Quaternion.Inverse(Body.rotation) * linear;
                    angular = Quaternion.Inverse(Body.rotation) * angular;
                }
                On = true;
                Body.WakeUp();
                float time = Number("forcetime");
                offAt = time > 0f ? Time.time + time : float.MaxValue;
            }

            internal override void FixedTick()
            {
                if (!On) return;
                if (!Body || Time.time >= offAt)
                {
                    On = false;
                    return;
                }
                if (Body.isKinematic) return;
                var turn = Follows ? Body.rotation : Quaternion.identity;
                Body.AddForce(turn * linear * scale, ForceMode.Acceleration);
                Body.AddTorque(turn * angular * scale, ForceMode.Acceleration);
            }
        }

        internal sealed class Thruster : PhysForce
        {
            private Vector3 at, direction;

            protected override void Attached()
            {
                at = HasFlag(IgnorePosition) ? Vector3.zero : Body.transform.InverseTransformPoint(Pose.position);
                direction = Body.transform.InverseTransformDirection(Pose.forward);
            }

            protected override void Setup(out Vector3 linear, out Vector3 angular)
            {
                Vector3 push = (HasFlag(Local) ? Body.transform.TransformDirection(direction) : Pose.forward) * (Force * SourceBsp.Units);
                if (HasFlag(MassFree)) push *= Body.mass;
                Vector3 arm = Body.transform.TransformPoint(at) - Body.worldCenterOfMass;
                linear = HasFlag(Linear) ? push / Body.mass : Vector3.zero;
                angular = HasFlag(Angular) ? AngularAcceleration(Body, Vector3.Cross(arm, push)) : Vector3.zero;
            }
        }

        internal sealed class Torque : PhysForce
        {
            protected override void Setup(out Vector3 linear, out Vector3 angular)
            {
                linear = Vector3.zero;
                angular = Vector3.zero;
                if (!Keys.TryGetVector("axis", out var end)) return;
                // source spins right handed, unity left. swapping two axes flips the sign of every spin.
                angular = (SourceBsp.World(end) - Pose.position).normalized * (-Force * Mathf.Deg2Rad);
            }
        }

        // server/phys_controller.cpp:480-830 CMotorController and CPhysMotor.
        internal sealed class Motor : Logic
        {
            private const uint StartOn = 1, NoCollide = 2, Hinged = 4;
            private Rigidbody body;
            private HingeJoint hinge;
            private Vector3 axis;
            private float target, speed, spinUp, extra, factor;
            private float lastSpeed, lastAcceleration, lastForce;
            private bool turning;
            internal float Speed => speed;

            internal override void Activate()
            {
                axis = Keys.TryGetVector("axis", out var end) ? SourceBsp.World(end) - Pose.position : Vector3.zero;
                if (axis.magnitude <= SourceBsp.Units)
                {
                    Log.Warn("phys_motor " + Keys.Get("targetname") + " has no axis, bye.");
                    Map.RemoveActor(Actor, null);
                    return;
                }
                axis = -axis.normalized;
                target = Number("speed");
                spinUp = Number("spinup");
                extra = Number("addangaccel");
                factor = Number("inertiafactor", 1f);
                body = Map.PhysicsBody(Keys.Get("attach1"));
                if (!body) return;
                if (HasFlag(Hinged))
                {
                    hinge = body.gameObject.AddComponent<HingeJoint>();
                    hinge.autoConfigureConnectedAnchor = false;
                    hinge.anchor = body.transform.InverseTransformPoint(Pose.position);
                    hinge.connectedAnchor = Pose.position;
                    hinge.axis = body.transform.InverseTransformDirection(axis);
                    if (HasFlag(NoCollide)) Map.IgnoreWorld(body);
                }
                if (HasFlag(StartOn)) turning = true;
            }

            private float Acceleration => Mathf.Abs(spinUp != 0f ? target / spinUp : target);

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "turnon": if (body) { turning = true; body.WakeUp(); } return true;
                    case "turnoff": turning = false; speed = 0f; return true;
                    case "setspeed":
                        if (!TryNumber(parameter, out float value) || value == target) return true;
                        target = value;
                        turning = true;
                        if (body) body.WakeUp();
                        return true;
                    default: return false;
                }
            }

            internal override void FixedTick()
            {
                if (!body || body.isKinematic) return;
                if (turning) speed = Mathf.MoveTowards(speed, target, Acceleration * Time.fixedDeltaTime);
                if (speed == 0f) return;
                // everything below is per unit of inertia, which is why there is no inertia in it.
                float current = Vector3.Dot(body.angularVelocity, axis) * Mathf.Rad2Deg;
                float wanted = speed - current;
                float push = wanted * factor;
                if (Mathf.Abs(lastAcceleration) > 0f)
                {
                    float change = current - lastSpeed;
                    if (change * wanted > 0f) push += lastForce * (1f - Mathf.Clamp01(change / lastAcceleration));
                    else if (current != 0f && Mathf.Abs(change / lastAcceleration) < .05f) push += lastForce;
                }
                float most = factor * (Acceleration + extra);
                if (most != 0f) push = Mathf.Clamp(push, -most, most);
                lastForce = lastAcceleration = push;
                lastSpeed = current;
                body.AddTorque(axis * (push * Mathf.Deg2Rad), ForceMode.Acceleration);
            }

            internal override void Removed() { if (hinge) Destroy(hinge); }
        }

        private Collider[] worldShapes;
        private void IgnoreWorld(Rigidbody body)
        {
            if (worldShapes == null)
            {
                var found = new List<Collider>();
                var root = visualGeometry != null ? visualGeometry.Root : gameObject;
                foreach (var shape in root.GetComponentsInChildren<Collider>(true))
                    if (!shape.isTrigger && !shape.attachedRigidbody && !shape.GetComponentInParent<GNPC>()) found.Add(shape);
                worldShapes = found.ToArray();
            }
            foreach (var own in body.GetComponentsInChildren<Collider>())
                foreach (var shape in worldShapes)
                    if (shape && own != shape) Physics.IgnoreCollision(own, shape);
        }

        // server/phys_controller.cpp:880-1130 CKeepUpright.
        internal sealed class KeepUpright : Logic
        {
            private const float SourceTick = .015f;
            private Rigidbody body;
            private Vector3 goal;
            private float limit;
            private bool on, dampAll;

            internal override void Activate()
            {
                goal = Pose.up;
                limit = Number("angularlimit", 15f);
                on = !HasFlag(1);
                body = Map.PhysicsBody(Keys.Get("attach1"));
                if (!body)
                {
                    Map.RemoveActor(Actor, null);
                    return;
                }
                // the sdk really does check the map name for this one. the buggy on the first coast map hangs off a crane.
                dampAll = limit == 150f && Map.ActorOf(body.gameObject)?.Entity.Kind.StartsWith("prop_vehicle_", StringComparison.Ordinal) == true;
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "turnon": on = true; return true;
                    case "turnoff": on = false; return true;
                    case "setangularlimit": if (TryNumber(parameter, out float value)) limit = value; return true;
                    default: return false;
                }
            }

            internal override void FixedTick()
            {
                if (!on || !body || body.isKinematic || body.IsSleeping()) return;
                float dt = Time.fixedDeltaTime;
                Vector3 up = body.transform.up, turn = Vector3.Cross(up, goal);
                float sine = turn.magnitude;
                turn = sine > 1e-6f ? turn / sine : Vector3.zero;
                float angle = Mathf.Atan2(sine, Vector3.Dot(up, goal)) * Mathf.Rad2Deg;
                Vector3 spin = body.angularVelocity * Mathf.Rad2Deg;
                float change = angle / dt - (dampAll ? 0f : Vector3.Dot(spin, turn));
                // the limit is per source tick, not per second.
                change = Mathf.Clamp(change, -limit, limit) * (dampAll ? 1f : dt / SourceTick);
                Vector3 result = turn * change;
                if (dampAll) result -= spin;
                body.AddTorque(result * Mathf.Deg2Rad, ForceMode.VelocityChange);
            }
        }

        // server/physobj.cpp:60-350 CPhysicsSpring.
        internal sealed class Spring : Logic
        {
            private Rigidbody first, second;
            private Vector3 from, to;
            private float constant, damping, relative, length;
            internal float Length => Vector3.Distance(End(first, from), End(second, to)) / SourceBsp.Units;

            private static Vector3 End(Rigidbody body, Vector3 at) => body ? body.transform.TransformPoint(at) : at;

            internal override void Activate()
            {
                constant = Number("constant", 150f);
                damping = Number("damping", 2f);
                relative = Number("relativedamping", .01f);
                from = Pose.position;
                to = Keys.TryGetVector("springaxis", out var end) ? SourceBsp.World(end) : from;
                length = Number("length") * SourceBsp.Units;
                if (length <= 0f) length = Vector3.Distance(from, to);
                first = Map.PhysicsBody(Keys.Get("attach1"));
                second = Map.PhysicsBody(Keys.Get("attach2"));
                if (first && !second) (first, second) = (null, first);
                if (!second || first == second)
                {
                    Log.Warn("phys_spring " + Keys.Get("targetname") + " has nothing to pull on, bye.");
                    Map.RemoveActor(Actor, null);
                    return;
                }
                if ((second.worldCenterOfMass - to).sqrMagnitude >= (second.worldCenterOfMass - from).sqrMagnitude) (from, to) = (to, from);
                if (first) from = first.transform.InverseTransformPoint(from);
                to = second.transform.InverseTransformPoint(to);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input is not ("setspringconstant" or "setspringlength" or "setspringdamping")) return false;
                if (!TryNumber(parameter, out float value)) return true;
                if (input == "setspringconstant") constant = value;
                else if (input == "setspringdamping") damping = value;
                else length = value * SourceBsp.Units;
                if (first) first.WakeUp();
                if (second) second.WakeUp();
                return true;
            }

            internal override void FixedTick()
            {
                if (!second) return;
                bool holdsFirst = first && !first.isKinematic, holdsSecond = !second.isKinematic;
                if (!holdsFirst && !holdsSecond || (!holdsFirst || first.IsSleeping()) && (!holdsSecond || second.IsSleeping())) return;
                Vector3 a = End(first, from), b = End(second, to), along = b - a;
                float now = along.magnitude;
                if (now < 1e-5f) return;
                along /= now;
                float stretch = now - length;
                if (HasFlag(1) && stretch <= 0f) return;
                Vector3 drift = second.GetPointVelocity(b) - (first ? first.GetPointVelocity(a) : Vector3.zero);
                float inverse = (holdsFirst ? 1f / first.mass : 0f) + (holdsSecond ? 1f / second.mass : 0f);
                float dt = Time.fixedDeltaTime;
                // implicit step. half life has springs of 8000 on a plank and an explicit one sends it to space.
                float pull = (constant * stretch + damping * Vector3.Dot(drift, along)) / (1f + (damping * dt + constant * dt * dt) * inverse);
                Vector3 force = along * pull + drift * (relative / (1f + relative * dt * inverse));
                if (holdsFirst) first.AddForceAtPosition(force, a);
                if (holdsSecond) second.AddForceAtPosition(-force, b);
            }
        }

        // server/physobj.cpp:1350-1495 CPhysConvert.
        internal sealed class Convert : Logic
        {
            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input != "converttarget") return false;
                Fire("OnConvert", activator);
                var swap = Map.FindTarget(Keys.Get("swapmodel"), activator, caller);
                var found = new List<Actor>();
                string name = Keys.Get("target");
                if (name.StartsWith("!", StringComparison.Ordinal))
                {
                    if (Map.FindTarget(name, activator, caller) is { } special) found.Add(special);
                }
                else found.AddRange(Map.FindAll(name));
                foreach (var actor in found)
                {
                    if (swap != null) Map.setPropModel?.Invoke(actor.Entity, swap.Entity.Keys.Get("model"));
                    Map.MakePhysical(actor, HasFlag(1), HasFlag(2), Number("massoverride"));
                    if (swap != null) break;
                }
                return true;
            }
        }

        internal bool MakePhysical(Actor actor, bool asleep, bool debris, float mass)
        {
            var obj = actor.Object;
            if (!obj || actor.Npc) return false;
            obj.TryGetComponent<Rigidbody>(out var body);
            if (body && !body.isKinematic)
            {
                Log.Warn("phys_convert " + actor.Entity.Keys.Get("targetname") + " is already doing physics.");
                return false;
            }
            StopMaterialMotion(actor);
            if (actor.Motion != null) { StopCoroutine(actor.Motion); actor.Motion = null; }
            Reparent(actor, transform);
            bool solid = false;
            foreach (var shape in obj.GetComponents<Collider>())
            {
                if (shape is MeshCollider { convex: false } mesh) mesh.convex = true;
                solid |= !shape.isTrigger;
            }
            if (!solid) return false;
            if (!body) body = obj.AddComponent<Rigidbody>();
            WaterPhysics?.Configure(body, actor.Entity);
            Steady(body);
            if (mass > 0f) body.mass = mass;
            body.isKinematic = false;
            if (debris) SourceCollision.Set(obj, SourceMask.Physics | SourceMask.Shot, true);
            FilterContacts(obj, SourceMask.Physics, actor);
            RegisterPhysicsObject?.Invoke(body);
            if (asleep) body.Sleep();
            else body.WakeUp();
            return true;
        }

        // server/physobj.cpp:1908.
        internal sealed class MassCenter : Logic
        {
            internal override void Activate()
            {
                var target = Map.FindTarget(Keys.Get("target"));
                if (target == null) return;
                var body = BodyOf(target);
                if (body) body.centerOfMass = Quaternion.Inverse(body.rotation) * (Pose.position - body.position);
                Map.RemoveActor(Actor, null);
            }
        }

        // server/props.cpp:381-440. the prop hangs crooked until something lets it move, then it snaps to where the mapper wanted it.
        internal void EnableMotion(Actor actor)
        {
            if (!actor.Object || !actor.Object.TryGetComponent<Rigidbody>(out var body) || !body.isKinematic) return;
            foreach (var fixup in actors)
            {
                if (fixup.Entity.Kind != "point_enable_motion_fixup" || fixup.Removed || !fixup.Object ||
                    fixup.Object.transform.parent != actor.Object.transform) continue;
                Vector3 spot = fixup.Object.transform.position;
                var facing = fixup.Object.transform.rotation;
                RemoveActor(fixup, null);
                Place(actor, spot, facing);
                Physics.SyncTransforms();
                break;
            }
            body.isKinematic = false;
            body.WakeUp();
            Fire(actor, "OnMotionEnabled", actor.Object);
        }

        // server/physics_cannister.cpp.
        internal sealed class Cannister : Logic
        {
            private const uint Asleep = 1;
            private Rigidbody body;
            private Transform nozzle;
            private AudioSource gas;
            private SteamFx jet;
            private Vector3 linear, angular;
            private float health, fuel, offAt, onAt;
            private bool gone, waiting;
            private GameObject launcher;
            internal bool Burning { get; private set; }
            internal override bool TakesHits => !gone;

            internal override void Spawn()
            {
                health = Number("health");
                if (health <= 0f) health = 25f;
                fuel = Number("fuel");
            }

            internal override void Activate()
            {
                if (!Actor.Object.GetComponentInChildren<Collider>())
                {
                    Map.RemoveActor(Actor, null);
                    return;
                }
                if (!Actor.Object.TryGetComponent(out body)) body = Actor.Object.AddComponent<Rigidbody>();
                body.isKinematic = false;
                body.maxAngularVelocity = MaxSpin;
                Map.WaterPhysics?.Configure(body, Actor.Entity);
                Steady(body);
                Map.RegisterPhysicsObject?.Invoke(body);
                nozzle = Map.visualGeometry?.Rig(Actor.Object, Keys.Get("model"), (int)Number("skin"))?.Attachment("nozzle");
                waiting = HasFlag(Asleep);
                if (waiting) body.Sleep();
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "activate": Launch(activator, SourceBsp.Direction(new Vector3(0f, .1f, -.25f))); return true;
                    case "deactivate": Stop(); return true;
                    case "explode": Explode(activator); return true;
                    case "wake": if (body) body.WakeUp(); return true;
                    default: return false;
                }
            }

            internal override void Handled(HandUse use, GameObject player)
            {
                launcher = player;
                if (use == HandUse.Launch) Launch(player, Vector3.zero);
            }

            internal override bool Hurt(float damage, Hit kind, Vector3 from, GameObject attacker)
            {
                if (gone) return false;
                if (Burning)
                {
                    if (Time.time - onAt > .1f && kind is Hit.Bullet or Hit.Burn or Hit.Blast) Explode(attacker);
                    return true;
                }
                health -= damage;
                if (health < 0f) Explode(attacker);
                else if (kind == Hit.Blast || kind == Hit.Generic && UnityEngine.Random.Range(1, 101) < 50)
                    Launch(attacker, (Pose.position - from).normalized);
                return true;
            }

            private void Launch(GameObject activator, Vector3 offset)
            {
                if (Burning || fuel <= 0f || !body || gone) return;
                launcher = activator;
                // attachments point down unity right, and the gas comes out along the source z of this one.
                Vector3 at = nozzle ? nozzle.position : body.worldCenterOfMass - Pose.up * .3f;
                Vector3 outward = nozzle ? nozzle.up : -Pose.up;
                Vector3 push = (outward * -5f + offset).normalized;
                Fire("OnActivate", activator);
                float thrust = Number("thrust");
                Vector3 force = push * (thrust * SourceBsp.Units * body.mass);
                linear = Quaternion.Inverse(body.rotation) * (force / body.mass);
                angular = Quaternion.Inverse(body.rotation) * AngularAcceleration(body, Vector3.Cross(at - body.worldCenterOfMass, force));
                body.WakeUp();
                Burning = true;
                onAt = Time.time;
                offAt = Time.time + fuel;
                float extra = Mathf.Clamp01(thrust / 5000f);
                jet = new SteamFx
                {
                    Emit = true, Spread = 15f * thrust * .001f, Speed = 128f + 100f * extra, StartSize = 10f, EndSize = 25f,
                    Rate = 52f + (int)extra * 20, JetLength = 64f, Alpha = Mathf.Clamp01(Number("renderamt", 255f) / 255f)
                };
                if (Keys.TryGetVector("rendercolor", out var rgb)) jet.Tint = new Color(rgb.x / 255f, rgb.y / 255f, rgb.z / 255f, 1f);
                gas = Map.LoopSound(Keys.Get("gassound"), Pose);
            }

            private void Stop()
            {
                if (!Burning) return;
                Burning = false;
                fuel = 0f;
                jet = null;
                if (gas) Destroy(gas.gameObject);
            }

            private void Explode(GameObject attacker)
            {
                if (gone) return;
                gone = true;
                Stop();
                Vector3 at = body ? body.worldCenterOfMass : Pose.position;
                Map.Boom(at, Number("expdamage"));
                // ExplosionCreate gets no radius from the cannister, so expradius sits there unused. valve moment.
                Map.MapBlast(at, Number("expdamage") * 2.5f, Number("expdamage"), attacker ? attacker : launcher, Actor);
                Map.RemoveActor(Actor, attacker);
            }

            internal override void Tick()
            {
                if (jet != null) EmitSteam(jet, nozzle ? nozzle.position : Pose.position, Pose.rotation * linear.normalized * -1f, Time.deltaTime);
            }

            internal override void FixedTick()
            {
                if (!body) return;
                if (waiting && !body.IsSleeping())
                {
                    waiting = false;
                    Fire("OnAwakened");
                }
                if (!Burning) return;
                if (Time.time >= offAt)
                {
                    Stop();
                    return;
                }
                body.AddForce(body.rotation * linear, ForceMode.Acceleration);
                body.AddTorque(body.rotation * angular, ForceMode.Acceleration);
            }

            internal override void Removed() => Stop();
        }
    }
}
