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

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private static Logic SensorLogic(string kind) => kind switch
        {
            "point_anglesensor" => new AngleSensor(),
            "point_velocitysensor" => new VelocitySensor(),
            "point_angularvelocitysensor" => new SpinSensor(),
            "logic_measure_movement" => new MeasureMovement(),
            "logic_scene_list_manager" => new SceneList(),
            "info_target_gunshipcrash" or "info_target_helicopter_crash" => new CrashTarget(),
            "info_apc_missile_hint" => new MissileHint(),
            "point_flesh_effect_target" => new FleshTarget(),
            _ => null
        };

        // pointanglesensor.cpp:22-330
        private sealed class AngleSensor : Logic
        {
            private Actor target, lookAt;
            private float facingSince = -1f;
            private bool fired;
            private string lastDirection;
            private float lastPercent = float.NaN;

            // m_flDotTolerance only gets written by the key, so no key means a dot of zero.
            private float Tolerance => Keys.Get("tolerance").Length > 0 ? Mathf.Cos(Number("tolerance") * Mathf.Deg2Rad) : 0f;

            internal override void Activate()
            {
                target ??= Map.Find(Keys.Get("target"));
                lookAt ??= Map.Find(Keys.Get("lookatname"));
            }

            private static bool Valid(Actor actor) => actor is { Removed: false } && BodyObject(actor);

            private bool Facing(out float dot)
            {
                dot = 0f;
                if (!Valid(target) || !Valid(lookAt)) return false;
                Vector3 direction = HasFlag(1) ? FacingOf(lookAt) * Vector3.forward :
                    (BodyObject(lookAt).transform.position - BodyObject(target).transform.position).normalized;
                dot = Vector3.Dot(direction, FacingOf(target) * Vector3.forward);
                return dot >= Tolerance;
            }

            internal override void Tick()
            {
                if (!Actor.Enabled || !Valid(target)) return;
                Vector3 forward = SourceBsp.Direction(FacingOf(target) * Vector3.forward);
                string direction = FormattableString.Invariant($"{forward.x:0.######} {forward.y:0.######} {forward.z:0.######}");
                if (direction != lastDirection) Fire("TargetDir", null, lastDirection = direction);
                if (!Valid(lookAt)) return;
                if (Facing(out float dot))
                {
                    if (!fired)
                    {
                        if (facingSince < 0f) facingSince = Time.time;
                        if (Time.time >= facingSince + Number("duration"))
                        {
                            fired = true;
                            Fire("OnFacingLookat");
                        }
                    }
                }
                else
                {
                    fired = false;
                    facingSince = -1f;
                }
                float percent = Mathf.Approximately(Tolerance, 1f) ? dot >= 1f ? 1f : 0f : Mathf.InverseLerp(Tolerance, 1f, dot);
                if (Alive && percent != lastPercent) Fire("FacingPercentage", null, lastPercent = percent);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "enable": case "disable": case "toggle":
                        Actor.Enabled = input == "enable" || input == "toggle" && !Actor.Enabled;
                        return true;
                    case "test":
                        Fire(Facing(out _) ? "OnFacingLookat" : "OnNotFacingLookat", activator);
                        return true;
                    case "settargetentity":
                        Keys["target"] = parameter;
                        target = Map.FindTarget(parameter, activator, caller);
                        return true;
                    default: return false;
                }
            }
        }

        // what vphysics would report, or how far the thing really moved when it is not a physics object.
        private sealed class MotionSample
        {
            private Vector3 position;
            private Quaternion rotation;
            private bool primed;
            internal Vector3 Velocity, Spin;
            internal bool Physical;

            internal void Read(Actor actor, float dt)
            {
                var pose = BodyObject(actor).transform;
                var body = BodyOf(actor);
                Physical = body && !body.isKinematic;
                if (Physical)
                {
                    Velocity = body.linearVelocity / SourceBsp.Units;
                    Spin = body.angularVelocity * Mathf.Rad2Deg;
                }
                else if (primed && dt > 0f)
                {
                    Velocity = (pose.position - position) / (SourceBsp.Units * dt);
                    (pose.rotation * Quaternion.Inverse(rotation)).ToAngleAxis(out float angle, out var axis);
                    if (angle > 180f) angle -= 360f;
                    Spin = float.IsFinite(axis.x) && Mathf.Abs(angle) > .0001f ? axis * (angle / dt) : Vector3.zero;
                }
                else Velocity = Spin = Vector3.zero;
                primed = true;
                position = pose.position;
                rotation = pose.rotation;
            }
        }

        // PointAngularVelocitySensor.cpp:379-520
        private sealed class VelocitySensor : Logic
        {
            private readonly MotionSample motion = new();
            private Actor target;
            private Vector3 axis;
            private bool enabled;
            private float last;

            internal override void Spawn()
            {
                enabled = Number("enabled") != 0;
                // the key is an absolute point, not a direction. valve hands you a line helper in hammer.
                axis = Keys.TryGetVector("axis", out var point) ? (SourceBsp.World(point) - Pose.position).normalized :
                    (-Pose.position).normalized;
            }

            internal override void Activate() => target = Map.Find(Keys.Get("target"));

            internal override void FixedTick()
            {
                if (!enabled || target is not { Removed: false } || !BodyObject(target)) return;
                motion.Read(target, Time.fixedDeltaTime);
                float speed = axis != Vector3.zero ? Vector3.Dot(motion.Velocity, axis) : 1f;
                if (speed != last) Fire("Velocity", null, last = speed);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input is not ("enable" or "disable")) return false;
                enabled = input == "enable";
                return true;
            }
        }

        // PointAngularVelocitySensor.cpp:31-375
        private sealed class SpinSensor : Logic
        {
            private const int NoResult = -2;
            private readonly MotionSample motion = new();
            private Actor target;
            private Vector3 axis;
            private bool helper;
            private float threshold, interval, fireAt, lastSpeed;
            private int lastCompare = NoResult, lastFired = NoResult;

            internal override void Spawn()
            {
                threshold = Mathf.Abs(Number("threshold"));
                interval = Number("fireinterval", .2f);
                helper = Number("usehelper") != 0;
                if (Keys.TryGetVector("axis", out var point)) axis = (SourceBsp.World(point) - Pose.position).normalized;
            }

            internal override void Activate() => target = Map.Find(Keys.Get("target"));

            private bool HasTarget => target is { Removed: false } && BodyObject(target);

            private float Speed()
            {
                // turning in unity goes the other way round, so the axis reading flips.
                if (motion.Physical && helper) return -Vector3.Dot(motion.Spin, axis);
                if (motion.Physical) return motion.Spin.magnitude;
                var spin = Quaternion.Inverse(BodyObject(target).transform.rotation) * motion.Spin;
                return Mathf.Max(Mathf.Abs(spin.x), Mathf.Max(Mathf.Abs(spin.y), Mathf.Abs(spin.z)));
            }

            private int Compare(bool report)
            {
                if (!HasTarget) return 0;
                float speed = Speed();
                if (report && speed != lastSpeed) Map.Fire(Actor, "AngularVelocity", BodyObject(target),
                    (lastSpeed = speed).ToString(System.Globalization.CultureInfo.InvariantCulture), Actor.Object);
                return speed > threshold ? 1 : speed == threshold ? 0 : -1;
            }

            internal override void FixedTick()
            {
                if (!HasTarget) return;
                motion.Read(target, Time.fixedDeltaTime);
                int compare = Compare(true);
                if (!Alive) return;
                if (compare != lastCompare)
                {
                    if (compare == lastFired) fireAt = 0f;
                    else if (lastCompare != NoResult) fireAt = Time.time + interval;
                    lastCompare = compare;
                }
                else if (fireAt != 0f && Time.time >= fireAt)
                {
                    lastFired = compare;
                    fireAt = 0f;
                    Report(compare, Actor.Object);
                }
            }

            private void Report(int compare, GameObject activator)
            {
                if (compare < 0) Fire("OnLessThan", activator);
                if (compare == 0) Fire("OnEqualTo", activator);
                if (compare > 0) Fire("OnGreaterThan", activator);
                if (Alive && compare <= 0) Fire("OnLessThanOrEqualTo", activator);
                if (Alive && compare >= 0) Fire("OnGreaterThanOrEqualTo", activator);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "test":
                        Report(Compare(false), activator);
                        return true;
                    case "testwithinterval":
                        if (!HasTarget) return true;
                        fireAt = Time.time + interval;
                        lastFired = NoResult;
                        lastCompare = Compare(true);
                        return true;
                    default: return false;
                }
            }
        }

        // logic_measure_movement.cpp:20-330. that is the trick behind breen's magic looking glass.
        private sealed class MeasureMovement : Logic
        {
            private Actor measure, reference, target, targetReference;
            private bool running = true, eye;
            private float scale;

            internal override void Spawn()
            {
                scale = Number("TargetScale");
                eye = Number("MeasureType") == 1;
            }

            internal override void Activate()
            {
                measure = Map.Find(Keys.Get("MeasureTarget"));
                reference = Map.Find(Keys.Get("MeasureReference"));
                target = Map.Find(Keys.Get("target"));
                targetReference = Map.Find(Keys.Get("TargetReference"));
            }

            private static bool Ready(Actor actor) => actor is { Removed: false } && BodyObject(actor);

            private bool Measured(out Vector3 position, out Quaternion rotation)
            {
                position = default;
                rotation = Quaternion.identity;
                if (IsPlayerName(Keys.Get("MeasureTarget")))
                {
                    var view = Map.PlayerEye;
                    if (!view) return false;
                    position = view.position;
                    rotation = view.rotation;
                    if (eye) return true;
                    // the player entity only ever yaws, and its origin sits at the feet.
                    if (Map.Player && Map.Player.TryGetComponent<Collider>(out var body))
                        position = new Vector3(position.x, body.bounds.min.y, position.z);
                    rotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
                    return true;
                }
                if (!Ready(measure)) return false;
                position = eye && measure.Npc ? measure.Npc.EyePosition() : BodyObject(measure).transform.position;
                rotation = FacingOf(measure);
                return true;
            }

            internal override void Tick()
            {
                if (!running || !Ready(reference) || !Ready(target) || !Ready(targetReference) ||
                    !Measured(out var position, out var rotation)) return;
                var back = Quaternion.Inverse(rotation);
                Vector3 offset = back * (BodyObject(reference).transform.position - position);
                if (scale != 0f && scale != 1f) offset /= scale;
                var turn = Quaternion.Inverse(back * FacingOf(reference));
                var anchor = FacingOf(targetReference);
                Place(target, BodyObject(targetReference).transform.position + anchor * (turn * -offset), anchor * turn);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "enable": case "disable": running = input == "enable"; return true;
                    case "setmeasuretarget": Keys["MeasureTarget"] = parameter; Activate(); return true;
                    case "setmeasurereference": Keys["MeasureReference"] = parameter; reference = Map.Find(parameter); return true;
                    case "settarget": Keys["target"] = parameter; target = Map.Find(parameter); return true;
                    case "settargetreference": Keys["TargetReference"] = parameter; targetReference = Map.Find(parameter); return true;
                    case "settargetscale": if (TryNumber(parameter, out float value)) scale = value; return true;
                    default: return false;
                }
            }
        }

        // sceneentity.cpp:82-110,5540-5735. starting a later line retires everything listed before it.
        private sealed class SceneList : Logic
        {
            internal readonly Actor[] Scenes = new Actor[16];

            internal override void Activate()
            {
                for (int i = 0; i < Scenes.Length; i++)
                {
                    string name = Keys.Get("scene" + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if (name.Length == 0) continue;
                    var found = Map.Find(name);
                    if (found?.Entity.Kind is "logic_choreographed_scene" or "instanced_scripted_scene" or "logic_scene_list_manager")
                        Scenes[i] = found;
                    else Log.Warn($"[Source] scene list {Keys.Get("targetname")} has no scene called {name} in slot {i}.");
                }
            }

            internal void Started(Actor scene, int depth)
            {
                bool found = false;
                for (int i = Scenes.Length - 1; i >= 0; i--)
                {
                    if (Scenes[i] is not { Removed: false } entry) continue;
                    if (found) Drop(entry);
                    else found = entry == scene;
                }
                if (found && depth < 8) Map.SceneListStarted(Actor, depth + 1);
            }

            private void Drop(Actor entry)
            {
                if (entry.Logic is SceneList list) list.Shutdown();
                else Map.RemoveActor(entry, Actor.Object);
            }

            private void Shutdown()
            {
                // mark ourselves first so two lists that hold each other do not go in circles.
                var held = (Actor[])Scenes.Clone();
                Array.Clear(Scenes, 0, Scenes.Length);
                foreach (var entry in held)
                    if (entry is { Removed: false }) Drop(entry);
                Map.RemoveActor(Actor, Actor.Object);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input != "shutdown") return false;
                Shutdown();
                return true;
            }
        }

        internal void StartedScene(Actor scene) => SceneListStarted(scene);

        private void SceneListStarted(Actor scene, int depth = 0)
        {
            foreach (var logic in logics.ToArray())
                if (logic is SceneList list && list.Alive) list.Started(scene, depth);
        }

        private static readonly List<CrashTarget> crashTargets = new();

        // npc_combinegunship.cpp:166-213 and npc_attackchopper.cpp:187
        internal sealed class CrashTarget : Logic
        {
            internal Vector3 Position => Pose.position;
            internal bool Usable => Alive && Actor.Enabled;
            internal override void Activate() => crashTargets.Add(this);
            internal override void Removed() => crashTargets.Remove(this);
            internal void Crashed() { if (Alive) Fire("OnCrashed"); }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (Kind != "info_target_gunshipcrash" || input is not ("enable" or "disable")) return false;
                Actor.Enabled = input == "enable";
                return true;
            }
        }

        // npc_combinegunship.cpp:1907-1965. any reports a target that exists but is behind something right now.
        internal static CrashTarget GunshipCrashTarget(Vector3 from, LayerMask solid, out bool any)
        {
            any = false;
            CrashTarget nearest = null;
            float best = float.MaxValue;
            foreach (var target in crashTargets)
            {
                if (!target.Usable || target.Kind != "info_target_gunshipcrash") continue;
                any = true;
                float distance = (target.Position - from).sqrMagnitude;
                if (distance >= best || Physics.Linecast(from, target.Position, solid, QueryTriggerInteraction.Ignore)) continue;
                best = distance;
                nearest = target;
            }
            return nearest;
        }

        internal static CrashTarget HelicopterCrashTarget() =>
            crashTargets.Find(target => target.Usable && target.Kind == "info_target_helicopter_crash");

        private static readonly List<MissileHint> missileHints = new();

        private sealed class MissileHint : Logic
        {
            internal Actor Target;
            internal Bounds Local;

            internal override void Activate()
            {
                Target = Map.Find(Keys.Get("target"));
                if (Target == null || !Map.LocalModelBounds(Actor, out Local)) return;
                foreach (var renderer in Actor.Object.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
                foreach (var collider in Actor.Object.GetComponentsInChildren<Collider>()) collider.enabled = false;
                missileHints.Add(this);
            }

            internal override void Removed() => missileHints.Remove(this);
        }

        // weapon_rpg.cpp:836-888 CInfoAPCMissileHint::FindAimTarget. leads the car into whatever is behind it.
        internal static Transform MissileHintTarget(string name, Vector3 missile, Vector3 missileVelocity, Vector3 enemy, Vector3 enemyVelocity)
        {
            const float prediction = 3f;
            if (string.IsNullOrEmpty(name)) return null;
            float speed = missileVelocity.magnitude;
            for (int i = missileHints.Count - 1; i >= 0; i--)
            {
                var hint = missileHints[i];
                if (!hint.Alive || !Match(name, hint.Keys.Get("targetname")) || hint.Target.Removed || !BodyObject(hint.Target)) continue;
                Vector3 toHint = CenterOf(hint.Target) - missile;
                float distance = toHint.magnitude;
                if (Vector3.Dot(toHint.normalized, (enemy - missile).normalized) < .866f) continue;
                Vector3 from = hint.Pose.InverseTransformPoint(enemy);
                Vector3 delta = hint.Pose.InverseTransformVector(enemyVelocity * prediction);
                if (!BoxInterval(hint.Local, from, delta, out float enter, out float exit)) continue;
                float time = speed > 0f ? distance / speed / prediction : 0f;
                if (time < enter * enter || time > exit * exit) continue;
                return BodyObject(hint.Target).transform;
            }
            return null;
        }

        private static bool BoxInterval(Bounds box, Vector3 from, Vector3 delta, out float enter, out float exit)
        {
            enter = 0f;
            exit = 1f;
            for (int axis = 0; axis < 3; axis++)
            {
                float low = box.min[axis] - from[axis], high = box.max[axis] - from[axis];
                if (Mathf.Abs(delta[axis]) < .00001f)
                {
                    if (low > 0f || high < 0f) return false;
                    continue;
                }
                float a = low / delta[axis], b = high / delta[axis];
                enter = Mathf.Max(enter, Mathf.Min(a, b));
                exit = Mathf.Min(exit, Mathf.Max(a, b));
                if (enter > exit) return false;
            }
            return true;
        }

        // bmodel bounds in the local space of the brush object.
        internal bool LocalModelBounds(Actor actor, out Bounds bounds)
        {
            bounds = default;
            string name = actor.Entity.Keys.Get("model");
            if (helicopterModels != null && name.StartsWith("*", StringComparison.Ordinal) &&
                int.TryParse(name.Substring(1), out int index) && index > 0 && index < helicopterModels.Length)
            {
                var min = SourceBsp.World(helicopterModels[index].Min);
                var max = SourceBsp.World(helicopterModels[index].Max);
                bounds.SetMinMax(Vector3.Min(min, max), Vector3.Max(min, max));
                return true;
            }
            var box = actor.Object.GetComponent<BoxCollider>();
            if (!box) return false;
            bounds = new Bounds(box.center, box.size);
            return true;
        }

        private static readonly List<FleshTarget> fleshTargets = new();

        // npc_vortigaunt_episodic.cpp:3355-3412 and client/episodic/flesh_internal_material_proxy.cpp:25-200
        internal sealed class FleshTarget : Logic
        {
            private static readonly int[] Slots =
            {
                Shader.PropertyToID("_FleshEffectCenterRadius1"), Shader.PropertyToID("_FleshEffectCenterRadius2"),
                Shader.PropertyToID("_FleshEffectCenterRadius3"), Shader.PropertyToID("_FleshEffectCenterRadius4")
            };
            private float from, to, began, duration;
            private Light glow;

            internal float Radius
            {
                get
                {
                    if (duration <= 0f) return to;
                    float t = (Time.time - began) / duration;
                    return t >= 1f ? to : Mathf.Lerp(from, to, t * t * (3f - 2f * t));
                }
            }

            internal override void Spawn() => to = Number("radius");
            internal override void Activate() => fleshTargets.Add(this);

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input != "setradius") return false;
                var parts = parameter.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || !TryNumber(parts[0], out float radius)) return true;
                // the client keeps the old target radius as its start, even halfway through a blend.
                from = to;
                to = radius;
                duration = parts.Length > 1 && TryNumber(parts[1], out float time) ? time : 0f;
                began = Time.time;
                return true;
            }

            internal override void Tick()
            {
                float radius = Mathf.Max(0f, Radius) * SourceBsp.Units;
                int slot = fleshTargets.IndexOf(this);
                if (slot >= 0 && slot < Slots.Length)
                {
                    Vector4 sphere = Pose.position;
                    sphere.w = radius;
                    Shader.SetGlobalVector(Slots[slot], sphere);
                }
                if (radius <= 0f)
                {
                    if (glow) glow.enabled = false;
                    return;
                }
                if (!glow)
                {
                    // HL2: alyx_interior swaps to a see through flesh shader inside this sphere. no such material here, so it glows.
                    glow = Actor.Object.AddComponent<Light>();
                    glow.type = LightType.Point;
                    glow.color = new Color(.45f, 1f, .35f);
                }
                glow.enabled = true;
                glow.range = radius * 2f;
                glow.intensity = 2.5f;
            }

            internal override void Removed()
            {
                int slot = fleshTargets.IndexOf(this);
                fleshTargets.Remove(this);
                if (slot < 0) return;
                for (int i = fleshTargets.Count; i < Slots.Length; i++) Shader.SetGlobalVector(Slots[i], Vector4.zero);
            }
        }
    }
}
