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
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private static readonly HashSet<int> gunShy = new();
        internal static bool PhysGunLocked(Rigidbody body) => body && gunShy.Contains(body.GetInstanceID());

        private static Logic JeepLogic(string model) => SourceRide.Drives(model) ? new Car() : new Apc();

        // attachments look down their own right side like everything else. only the yaw, rolling your head around in vr is evil.
        private static Pose SeatOf(SourceRig rig, Transform pose)
        {
            var eyes = rig ? rig.Attachment("vehicle_driver_eyes") : null;
            if (!eyes) return new Pose(pose.position + Vector3.up * (64f * SourceBsp.Units), Quaternion.Euler(0f, pose.eulerAngles.y, 0f));
            Vector3 way = Vector3.ProjectOnPlane(eyes.right, Vector3.up);
            return new Pose(eyes.position, way.sqrMagnitude > .01f ? Quaternion.LookRotation(way) : Quaternion.Euler(0f, pose.eulerAngles.y, 0f));
        }

        // one gordon, one chair.
        private void EmptySeats(Logic except)
        {
            SourceGameHooks.LeaveVehicle();
            foreach (var logic in logics.ToArray()) if (logic != except && logic.Seated) logic.Eject();
        }

        // vehicle_jeep.cpp, vehicle_jeep_episodic.cpp and vehicle_airboat.cpp. our own car does the driving, this does the paperwork.
        internal sealed class Car : Logic
        {
            private const float SearchRadius = 2048f;
            private readonly List<Actor> blockers = new();
            private SourceRide ride;
            private GameObject shell;
            private int body;
            private bool locked, entranceLocked, exitLocked, off, attack, attack2, driving;
            internal bool Driven => ride?.Driven == true;
            internal bool Works => ride != null && Alive;
            internal bool CanBoard => !locked;
            internal Rigidbody Body => Alive ? Pose.GetComponentInChildren<Rigidbody>() : null;
            private bool Boat => Kind == "prop_vehicle_airboat";

            internal override void Spawn() => locked = Number("vehiclelocked") != 0f;

            internal override void Activate()
            {
                var old = Actor.Object;
                ride = SourceRide.Spawn(Keys.Get("model"), Pose.position, Pose.rotation, Map, Entered, Left);
                if (ride == null)
                {
                    Log.Warn($"[Source] {Kind} {Keys.Get("targetname")} has no car to spawn, it stays a prop.");
                    return;
                }
                // the map model just marks the parking spot.
                shell = old;
                Actor.Object = ride.Object;
                Actor.BaseScale = Pose.localScale;
                Actor.Home = Pose.localPosition;
                Actor.Rest = Actor.OpenRotation = Pose.localRotation;
                foreach (var other in Map.actors)
                    if (other != Actor && !other.Removed && other.Object && other.Object.transform.parent == old.transform)
                        Reparent(other, Pose);
                old.SetActive(false);
                Map.visualGeometry?.Ambient.Track(ride.Object);
                if (Body) body = Body.GetInstanceID();
                if (Boat) ride.Gun = Number("enablegun") != 0f;
                else ride.Hopper = Number("cargovisible") != 0f;
                ride.Radar(false);
                Latch();
            }

            private void Latch()
            {
                ride.EntranceLocked = locked || entranceLocked;
                ride.ExitLocked = locked || exitLocked;
                ride.EngineOff = off;
            }

            private void Entered()
            {
                if (!Alive) return;
                attack = attack2 = true;
                driving = true;
                Fire("PlayerOn", Map.Player);
            }

            private void Left()
            {
                if (!driving) return;
                driving = false;
                if (Alive) Fire("PlayerOff", Map.Player);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (ride == null) return input is not ("kill" or "killhierarchy" or "setparent" or "clearparent" or "addoutput" or "skin");
                bool yes = parameter == "1" || parameter.Equals("true", StringComparison.OrdinalIgnoreCase);
                switch (input)
                {
                    case "lock": locked = true; break;
                    case "unlock": locked = false; break;
                    case "lockentrance": entranceLocked = true; break;
                    case "unlockentrance": entranceLocked = false; break;
                    case "lockexit": exitLocked = true; break;
                    case "unlockexit": exitLocked = false; break;
                    case "turnoff": off = true; break;
                    case "turnon": off = false; break;
                    case "handbrakeon": ride.Handbrake = true; return true;
                    case "handbrakeoff": ride.Handbrake = false; return true;
                    case "enablegun" when Boat: ride.Gun = yes; return true;
                    case "finishremovetaucannon" when !Boat: ride.Gun = false; return true;
                    case "exitvehicle": ride.Exit(); return true;
                    case "wake": if (Body) Body.WakeUp(); return true;
                    case "enableradar": ride.Radar(true); return true;
                    case "disableradar": ride.Radar(false); return true;
                    case "enableradardetectenemies": ride.RadarEnemies(); return true;
                    case "setcargohoppervisibility": ride.Hopper = yes; return true;
                    case "addbustertocargo": ride.AddBuster(); return true;
                    case "disablephysgun": gunShy.Add(body); return true;
                    case "enablephysgun": gunShy.Remove(body); return true;
                    case "createlinkcontroller": Block(); return true;
                    case "destroylinkcontroller": Unblock(); return true;
                    case "outsidetransition": Arrive(); return true;
                    default: return false;
                }
                Latch();
                return true;
            }

            // two circles nobody can path through, one per axle.
            private void Block()
            {
                blockers.RemoveAll(item => item.Removed || !item.Object);
                if (blockers.Count > 0) return;
                float half = 64f * SourceBsp.Units;
                foreach (float along in new[] { .65f, -1.35f })
                {
                    var spot = new GameObject("car link controller");
                    spot.transform.SetParent(Pose, false);
                    spot.transform.position = Pose.position + Pose.forward * (along * half);
                    // the axles are about 130 apart, valve takes .6 of that.
                    var actor = Map.Add(SourceBsp.ReadEntities("{ \"classname\" \"info_radial_link_controller\" \"radius\" \"78\" }")[0], spot);
                    blockers.Add(actor);
                }
                Map.ActivateNodeLinks(blockers);
            }

            private void Unblock()
            {
                foreach (var actor in blockers.ToArray()) Map.RemoveActor(actor, Actor.Object);
                blockers.Clear();
            }

            // the car didn't make it through the level change with you, so it finds itself a parking spot nearby.
            private void Arrive()
            {
                if (!Map.Player || Driven) return;
                Vector3 player = Map.Player.transform.position;
                float reach = SearchRadius * SourceBsp.Units;
                var spot = Map.actors.Where(actor => !actor.Removed && actor.Enabled && actor.Object && actor.Entity.Kind == "info_target_vehicle_transition" &&
                        Vector3.Distance(actor.Object.transform.position, player) <= reach)
                    .FirstOrDefault(actor => Physics.Raycast(actor.Object.transform.position + Vector3.up * (32f * SourceBsp.Units), Vector3.down,
                        160f * SourceBsp.Units, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                if (spot == null)
                {
                    Log.Warn("[Source] no parking spot for the car anywhere near you.");
                    return;
                }
                var at = spot.Object.transform;
                Vector3 to = at.position + Vector3.up * (24f * SourceBsp.Units);
                // vehicles are always 90 degrees off. at.right is where source says it looks.
                var facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(at.right, Vector3.up).normalized);
                Pose.SetPositionAndRotation(to, facing);
                if (!Body) return;
                Body.position = to;
                Body.rotation = facing;
                Body.linearVelocity = Body.angularVelocity = Vector3.zero;
            }

            internal override void Tick()
            {
                if (!Driven) return;
                bool one = SourceGameHooks.AttackHeld, two = SourceGameHooks.Attack2Held;
                if (one && !attack) Fire("PressedAttack", Map.Player);
                if (two && !attack2) Fire("PressedAttack2", Map.Player);
                if (one != attack) Fire("AttackAxis", Map.Player, one ? 1f : 0f);
                if (two != attack2) Fire("Attack2Axis", Map.Player, two ? 1f : 0f);
                (attack, attack2) = (one, two);
            }

            // vehicle_feet_passenger1 and enter2, turned around to face the way our cars do.
            internal Pose PassengerSeat => new(Pose.position + Pose.rotation * (new Vector3(19.7f, 0f, -21.2f) * SourceBsp.Units), Pose.rotation);
            internal Vector3 PassengerDoor => Pose.position + Pose.rotation * (new Vector3(86f, 0f, -37.5f) * SourceBsp.Units);

            internal override void Removed()
            {
                gunShy.Remove(body);
                if (shell) Destroy(shell);
                // kill already took it with the actor. a level change hasn't.
                if (ride?.Object) Destroy(ride.Object);
                ride = null;
            }
        }

        // hl2/vehicle_prisoner_pod.cpp and vehicle_choreo_generic.cpp. valve copied one into the other, i didn't.
        internal sealed class Pod : Logic
        {
            private const int Opened = 1, Closed = 2;
            private readonly SourceCameraRig view = new();
            private SourceRig rig;
            private GameObject rider;
            private Transform door;
            private bool locked, entering, leaving, forcedExit, leaveHeld;
            private Quaternion lastTurn;
            private float turned;
            private bool Coffin => Kind == "prop_vehicle_prisoner_pod";
            internal override bool Seated => rider;
            internal bool Locked => locked;
            internal bool Busy => entering || leaving;
            internal string Doing => rig ? rig.Sequence : "";

            internal override void Spawn() => locked = Number("vehiclelocked") != 0f;

            internal override void Activate()
            {
                rig = Map.visualGeometry?.Rig(Actor.Object, Keys.Get("model"), (int)Number("skin"));
                foreach (var part in Pose.GetComponentsInChildren<Collider>()) Map.usable[part] = Actor;
                lastTurn = Pose.rotation;
                if (!rig) return;
                rig.Cue += Cue;
                rig.Finished += Finished;
            }

            private void Cue(int id)
            {
                if (id is not (Opened or Closed)) return;
                locked = id == Closed;
                Fire(locked ? "OnClose" : "OnOpen");
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "lock": locked = true; return true;
                    case "unlock": locked = false; return true;
                    case "open":
                        if (rig && rig.Play("open") && Coffin) Map.MapSound("d3_citadel.pod_open", Pose.position, Pose.gameObject);
                        return true;
                    case "close":
                        // getting in shuts it already.
                        if (!locked && !entering && rig && rig.Play("close") && Coffin) Map.MapSound("d3_citadel.pod_close", Pose.position, Pose.gameObject);
                        return true;
                    case "entervehicle": GetIn(true); return true;
                    case "entervehicleimmediate": GetIn(false); return true;
                    case "exitvehicle": forcedExit = true; return true;
                    // HL2: clamps how far you can turn your head. yours is attached to you.
                    case "viewlock": return true;
                    case "use":
                        if (!locked && activator && Map.IsLocalPlayer(activator)) GetIn(true);
                        return true;
                    default: return false;
                }
            }

            private void GetIn(bool walk)
            {
                if (entering || rider || !Map.Player) return;
                Map.EmptySeats(this);
                rig?.Pose();
                if (!view.Mount(SeatOf(rig, Pose))) return;
                rider = Map.Player;
                leaveHeld = true;
                forcedExit = false;
                entering = walk && rig && rig.Play("enter1");
                Fire("PlayerOn", rider);
            }

            private void Finished(string sequence)
            {
                if (leaving) Out();
                else if (entering)
                {
                    entering = false;
                    rig.Play("idle");
                }
            }

            internal override void Tick()
            {
                float dt = Time.deltaTime;
                turned = dt > 0f ? Quaternion.Angle(lastTurn, Pose.rotation) / dt : 0f;
                lastTurn = Pose.rotation;
                if (!rider) return;
                if (!Map.ViewControlActive) view.Follow(SeatOf(rig, Pose));
                bool leave = SourceGameHooks.LeaveHeld, asked = forcedExit || leave && !leaveHeld;
                leaveHeld = leave;
                forcedExit = false;
                if (asked && !locked && !entering && !leaving && turned < .5f) StartExit();
            }

            private void StartExit()
            {
                door = null;
                string pick = null;
                for (int i = 1; rig && i <= 8 && pick == null; i++)
                {
                    var spot = rig.Attachment("exit" + i);
                    if (!spot || !Clear(spot.position)) continue;
                    door = spot;
                    pick = "exit" + i;
                }
                leaving = pick != null && rig.Play(pick);
                if (!leaving) Out();
            }

            private bool Clear(Vector3 eyes)
            {
                float u = SourceBsp.Units;
                foreach (var part in Physics.OverlapCapsule(eyes + Vector3.up * (8f - 16f) * u, eyes + Vector3.down * (44f * u), 15f * u,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (!part.transform.IsChildOf(Pose) && !(rider && part.transform.IsChildOf(rider.transform)) && !Map.IsLocalPlayer(part.gameObject)) return false;
                return true;
            }

            private void Out()
            {
                var who = rider;
                var at = door ? new Pose(door.position, Quaternion.identity) : SeatOf(rig, Pose);
                rider = null;
                door = null;
                entering = leaving = false;
                view.Leave(at);
                rig?.Play("idle");
                if (who) Fire("PlayerOff", who);
            }

            internal override void Eject() { if (rider) Out(); }

            internal override void Removed()
            {
                if (rider) view.Leave(SourceCameraSeat);
                rider = null;
            }

            private Pose SourceCameraSeat => Actor.Object ? SeatOf(rig, Pose) : view.Seat;
        }

        // episodic/prop_scalable.cpp. the core gets fat before it pops.
        internal sealed class CoreBall : Logic
        {
            private readonly (float From, float To, float Start, float Time)[] axes = { (1f, 1f, 0f, 0f), (1f, 1f, 0f, 0f), (1f, 1f, 0f, 0f) };
            private bool moving;

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                // source z is up, ours is y.
                int axis = input switch { "setscalex" => 0, "setscaley" => 2, "setscalez" => 1, _ => -1 };
                if (axis < 0) return false;
                string[] parts = parameter.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || !TryNumber(parts[0], out float goal)) return true;
                float time = parts.Length > 1 && TryNumber(parts[1], out float given) ? given : 0f;
                axes[axis] = (Now(axis), goal, UnityEngine.Time.time, time);
                moving = true;
                return true;
            }

            private float Now(int axis)
            {
                var (from, to, start, time) = axes[axis];
                return time <= 0f ? to : Mathf.Lerp(from, to, (UnityEngine.Time.time - start) / time);
            }

            internal override void Tick()
            {
                if (!moving) return;
                Pose.localScale = Vector3.Scale(Actor.BaseScale, new Vector3(Now(0), Now(1), Now(2)));
                moving = axes.Any(axis => UnityEngine.Time.time < axis.Start + axis.Time);
            }
        }

        private sealed class Passenger
        {
            internal Actor Npc;
            internal Car Car;
            internal bool Seated, Leaving;
        }

        private readonly Dictionary<Actor, Passenger> passengers = new();

        // ai_behavior_passenger.cpp, minus the backseat driving.
        private bool PassengerInput(Actor actor, string input, string parameter, GameObject activator)
        {
            passengers.TryGetValue(actor, out var seat);
            switch (input)
            {
                case "entervehicle": case "entervehicleimmediately":
                    if (seat != null)
                    {
                        // told to get back in while climbing out. happens to everyone.
                        seat.Leaving = false;
                        return true;
                    }
                    if (FindTarget(parameter, activator)?.Logic is not Car { Works: true } car)
                    {
                        Log.Warn($"[Source] {actor.Entity.Keys.Get("targetname")} can't find a car called '{parameter}'.");
                        return true;
                    }
                    passengers[actor] = seat = new Passenger { Npc = actor, Car = car };
                    StartCoroutine(RideAlong(seat, input == "entervehicleimmediately"));
                    return true;
                case "exitvehicle":
                    if (seat != null) seat.Leaving = true;
                    return true;
                case "cancelentervehicle":
                    if (seat is { Seated: false }) seat.Leaving = true;
                    return true;
                default: return false;
            }
        }

        private IEnumerator RideAlong(Passenger seat, bool now)
        {
            const float slow = 1.5f;
            var actor = seat.Npc;
            var car = seat.Car;
            bool Alive() => actor.Npc && !actor.Npc.IsDead && !actor.Removed && car.Works;
            while (Alive() && !seat.Leaving && reservedNpcs.ContainsKey(actor)) yield return null;
            if (!Alive() || seat.Leaving)
            {
                passengers.Remove(actor);
                yield break;
            }
            StopGoal(actor, false);
            var npc = actor.Npc;
            var state = Capture(actor);
            reservedNpcs[actor] = state;
            RefreshNpc(actor);
            var result = new MoveResult();
            while (!now && Alive() && !seat.Leaving)
            {
                Vector3 door = car.PassengerDoor;
                if (Flat(npc.transform.position - door).magnitude < 1.4f && Speed(car) < slow && car.CanBoard) break;
                if (Flat(npc.transform.position - door).magnitude >= 1.4f)
                    yield return MoveNpc(state, door, true, .6f, 4f, result, () => Alive() && !seat.Leaving);
                yield return new WaitForSeconds(.25f);
            }
            if (Alive() && !seat.Leaving)
            {
                Physics(false);
                Pose from = new(npc.transform.position, npc.transform.rotation);
                float climb = now ? 0f : PlayFirst("buggy_enter2", "Idle_to_Sit_Chair");
                for (float t = 0f; t < climb && Alive(); t += Time.deltaTime)
                {
                    float share = Mathf.SmoothStep(0f, 1f, t / climb);
                    var to = car.PassengerSeat;
                    Sit(new Pose(Vector3.Lerp(from.position, to.position, share), Quaternion.Slerp(from.rotation, to.rotation, share)));
                    yield return null;
                }
                seat.Seated = true;
                if (Alive()) Fire(car.Actor, "OnCompanionEnteredVehicle", npc.gameObject);
                float idle = PlayFirst("buggy_idle", "Sit_Chair"), again = Time.time + idle;
                while (Alive() && (!seat.Leaving || Speed(car) >= slow))
                {
                    if (idle > 0f && Time.time >= again)
                    {
                        idle = PlayFirst("buggy_idle", "Sit_Chair");
                        again = Time.time + idle;
                    }
                    Sit(car.PassengerSeat);
                    yield return null;
                }
                if (Alive())
                {
                    var start = car.PassengerSeat;
                    float step = PlayFirst("buggy_exit2", "Sit_Chair_to_Idle");
                    for (float t = 0f; t < step && Alive(); t += Time.deltaTime)
                    {
                        float share = Mathf.SmoothStep(0f, 1f, t / step);
                        Sit(new Pose(Vector3.Lerp(start.position, Ground(car.PassengerDoor), share), Quaternion.Slerp(start.rotation, Upright(start.rotation), share)));
                        yield return null;
                    }
                    if (Alive()) Sit(new Pose(Ground(car.PassengerDoor), Upright(car.PassengerSeat.rotation)));
                }
                if (npc) Physics(true);
                if (state.HasBody) state.Body.ScriptHold(null);
                if (car.Alive && npc) Fire(car.Actor, "OnCompanionExitedVehicle", npc.gameObject);
            }
            passengers.Remove(actor);
            if (reservedNpcs.TryGetValue(actor, out var owner) && owner == state) reservedNpcs.Remove(actor);
            if (!npc) yield break;
            Uncapture(state);
            RefreshNpc(actor);

            float PlayFirst(params string[] names)
            {
                foreach (string name in names)
                    if (!state.Studio || state.Studio.LookupSequence(name) >= 0) return PlaySequenceClip(state, name);
                return 0f;
            }

            void Sit(Pose at)
            {
                if (state.HasBody)
                {
                    state.Body.ScriptHold(at.position);
                    state.Body.ScriptSetYaw(at.rotation.eulerAngles.y);
                }
                else if (state.Agent && state.Agent.enabled) state.Agent.enabled = false;
                npc.transform.SetPositionAndRotation(at.position, at.rotation);
            }

            void Physics(bool on)
            {
                var mine = npc.GetComponentsInChildren<Collider>(true);
                foreach (var part in car.Pose.GetComponentsInChildren<Collider>(true))
                    foreach (var own in mine) UnityEngine.Physics.IgnoreCollision(part, own, !on);
                if (!state.HasBody && on && state.Agent) state.Agent.enabled = true;
            }

            static float Speed(Car car) => car.Body ? car.Body.linearVelocity.magnitude : 0f;
            static Quaternion Upright(Quaternion turn) => Quaternion.Euler(0f, turn.eulerAngles.y, 0f);
            static Vector3 Ground(Vector3 at) => UnityEngine.Physics.Raycast(at + Vector3.up, Vector3.down, out var hit, 3f,
                UnityEngine.Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point : at;
        }
    }
}
