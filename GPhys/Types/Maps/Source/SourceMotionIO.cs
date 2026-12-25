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
using System.Collections.Concurrent;
using System.Collections.Generic;
using GPhys.Abstracts;
using Unity.Collections;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    // what the map is doing to the local player's legs right now.
    internal static class SourcePlayerRules
    {
        internal static readonly HashSet<object> Ducking = new(), NoJump = new();
        internal static Vector3 Center;
        internal static float Radius, Width, Factor = 1f;
        internal static bool AutoDuck => Ducking.Count > 0;
        internal static bool Grounded => NoJump.Count > 0;

        // gamemovement.cpp:944 ComputeConstraintSpeedFactor.
        internal static float SpeedScale(Vector3 position, Vector3 wish)
        {
            if (Radius <= 0f) return 1f;
            Vector3 away = position - Center;
            float distance = away.magnitude, inner = Radius - Width;
            if (distance <= inner || distance >= Radius || Width <= 0f || Vector3.Dot(away, wish) < 0f) return 1f;
            return Mathf.Lerp(1f, Factor, (distance - inner) / Width);
        }
    }

    // COLLISION_GROUP_VEHICLE_CLIP. there is no layer to spare for it, so the solver gets asked per contact.
    internal static class SourceVehicleClips
    {
        private static readonly ConcurrentDictionary<int, byte> clips = new(), vehicles = new();
        private static bool listening;

        internal static void AddVehicle(Rigidbody body) { if (body) vehicles[body.GetInstanceID()] = 0; }

        internal static void Add(Collider clip)
        {
            clips[clip.GetInstanceID()] = 0;
            clip.hasModifiableContacts = true;
            if (listening) return;
            listening = true;
            Physics.ContactModifyEvent += Filter;
            Physics.ContactModifyEventCCD += Filter;
        }

        internal static void Remove(int id)
        {
            clips.TryRemove(id, out _);
            if (!clips.IsEmpty || !listening) return;
            listening = false;
            Physics.ContactModifyEvent -= Filter;
            Physics.ContactModifyEventCCD -= Filter;
        }

        // runs on the physics threads. no unity objects in here, only numbers.
        private static void Filter(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
        {
            for (int i = 0; i < pairs.Length; i++)
            {
                var pair = pairs[i];
                int other;
                if (clips.ContainsKey(pair.colliderInstanceID)) other = pair.otherBodyInstanceID;
                else if (clips.ContainsKey(pair.otherColliderInstanceID)) other = pair.bodyInstanceID;
                else continue;
                if (vehicles.ContainsKey(other)) continue;
                for (int c = 0; c < pair.contactCount; c++) pair.IgnoreContact(c);
            }
        }
    }

    internal sealed partial class SourceEntityIO
    {
        private static Logic MotionLogic(string kind) => kind switch
        {
            "trigger_vphysics_motion" => new MotionTrigger(),
            "trigger_playermovement" => new MovementTrigger(),
            "trigger_waterydeath" => new WateryDeath(),
            "trigger_weapon_dissolve" => new WeaponDissolve(),
            "func_vehicleclip" => new VehicleClip(),
            "point_playermoveconstraint" => new MoveConstraint(),
            _ => null
        };

        // server/bmodels.cpp:192-262 CFuncVehicleClip.
        internal sealed class VehicleClip : Logic
        {
            private Collider[] shapes;
            private int[] ids;

            internal override void Spawn()
            {
                shapes = Actor.Object.GetComponents<Collider>();
                ids = Array.ConvertAll(shapes, shape => shape.GetInstanceID());
                foreach (var shape in shapes)
                {
                    SourceVehicleClips.Add(shape);
                    shape.enabled = true;
                }
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input is not ("enable" or "disable")) return false;
                Actor.Enabled = input == "enable";
                foreach (var shape in shapes) if (shape) shape.enabled = Actor.Enabled;
                return true;
            }

            internal override void Activate()
            {
                foreach (var actor in Map.actors)
                    if (actor.Entity.Kind.StartsWith("prop_vehicle_", StringComparison.Ordinal) && !actor.Removed && actor.Object)
                        SourceVehicleClips.AddVehicle(BodyOf(actor));
            }

            internal override void Removed() { foreach (int id in ids) SourceVehicleClips.Remove(id); }
        }

        // server/triggers.cpp:4500-4850 CTriggerVPhysicsMotion.
        internal sealed class MotionTrigger : Logic
        {
            private float gravity, density, limit, limitDelta, linearScale, spinLimit, spinScale, force;
            private float limitTime, limitStart, limitStartTime;
            private Vector3 angles;
            private readonly Dictionary<GameObject, Pulse> trails = new();
            private readonly List<GameObject> lost = new();
            private string trail;

            internal override void Spawn()
            {
                gravity = Number("SetGravityScale", 1f);
                density = Number("SetAdditionalAirDensity");
                limit = Number("SetVelocityLimit");
                limitDelta = Number("SetVelocityLimitDelta");
                linearScale = Number("SetVelocityScale", 1f);
                spinLimit = Number("SetAngVelocityLimit");
                spinScale = Number("SetAngVelocityScale", 1f);
                force = Number("SetLinearForce");
                Keys.TryGetVector("SetLinearForceAngles", out angles);
                trail = Keys.Get("ParticleTrailMaterial");
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input == "setlinearforceangles")
                {
                    if (TryVector(parameter, out var turned)) angles = turned;
                    return true;
                }
                if (input == "setvelocitylimittime")
                {
                    var parts = parameter.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 2 || !TryNumber(parts[0], out float goal) || !TryNumber(parts[1], out float time)) return true;
                    limitStart = LinearLimit();
                    limitStartTime = Time.time;
                    limit = goal;
                    limitTime = time;
                    return true;
                }
                if (!input.StartsWith("set", StringComparison.Ordinal) || !TryNumber(parameter, out float value)) return false;
                switch (input)
                {
                    case "setgravityscale": gravity = value; return true;
                    case "setadditionalairdensity": density = value; return true;
                    case "setvelocitylimit": limit = value; return true;
                    case "setvelocitylimitdelta": limitDelta = value; return true;
                    case "setvelocityscale": linearScale = value; return true;
                    case "setangvelocitylimit": spinLimit = value; return true;
                    case "setangvelocityscale": spinScale = value; return true;
                    case "setlinearforce": force = value; return true;
                    default: return false;
                }
            }

            private float LinearLimit()
            {
                if (limitTime == 0f) return limit;
                float gone = Time.time - limitStartTime;
                if (gone < limitTime) return Mathf.LerpUnclamped(limitStart, limit, gone / limitTime);
                limitTime = 0f;
                return limit;
            }

            internal override void Touch(GameObject other, bool player)
            {
                if (player)
                {
                    // the episodes let you jump in here, half life 2 does not. gamemovement.cpp:2399.
                    if (Map.visualGeometry?.Episodic != true) SourcePlayerRules.NoJump.Add(this);
                }
                else if (trail.Length > 0) trails[other] = default;
            }

            internal override void EndTouch(GameObject other, bool player)
            {
                if (player) SourcePlayerRules.NoJump.Remove(this);
                trails.Remove(other);
            }

            internal override void Removed() => SourcePlayerRules.NoJump.Remove(this);

            internal override void Tick()
            {
                if (trails.Count == 0) return;
                lost.Clear();
                lost.AddRange(trails.Keys);
                foreach (var other in lost)
                {
                    if (!other || !other.TryGetComponent<Collider>(out var shape))
                    {
                        trails.Remove(other);
                        continue;
                    }
                    var pulse = trails[other];
                    float dt = Time.deltaTime, life = Number("ParticleTrailLifetime", 4f);
                    // HL2: c_entityparticletrail.cpp keeps the box around the thing full of dots. 16 a second looks like it.
                    while (pulse.Next(ref dt, 16f))
                    {
                        var box = shape.bounds;
                        var puff = Map.AddPuff(trail, box.center + Vector3.Scale(box.extents, new Vector3(UnityEngine.Random.Range(-1f, 1f),
                            UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f))));
                        if (puff == null) break;
                        puff.Die = life;
                        puff.StartSize = Number("ParticleTrailStartSize", 2f);
                        puff.EndSize = Number("ParticleTrailEndSize", 3f);
                    }
                    trails[other] = pulse;
                }
            }

            internal override void FixedTick()
            {
                if (!Actor.Enabled) return;
                foreach (var other in Actor.Contacts)
                {
                    if (!other || !other.TryGetComponent<Rigidbody>(out var body) || body.isKinematic || Map.IsLocalPlayer(other)) continue;
                    if (other.GetComponentInParent<GNPC>()) continue; // MOVETYPE_VPHYSICS only.
                    Simulate(body, Time.fixedDeltaTime);
                }
            }

            private void Simulate(Rigidbody body, float dt)
            {
                Vector3 linear = Vector3.zero, angular = Vector3.zero;
                if (gravity != 1f && body.useGravity) linear += (gravity - 1f) * Physics.gravity;
                if (force != 0f) linear += SourcePropModels.Rotation(angles) * Vector3.right * (force * SourceBsp.Units);
                float most = LinearLimit();
                if (density != 0f || most != 0f || linearScale != 1f || spinLimit != 0f || spinScale != 1f)
                {
                    Vector3 velocity = body.linearVelocity + linear * dt, spin = body.angularVelocity;
                    float speed = velocity.magnitude / SourceBsp.Units, spinSpeed = spin.magnitude * Mathf.Rad2Deg;
                    float scale = 0f, turnScale = 0f;
                    if (density != 0f)
                    {
                        // HL2: vphysics keeps a projected area per axis. the bounding box is the same thing with less homework.
                        float area = body.TryGetComponent<Collider>(out var shape) ? Area(shape.bounds.size) : .25f;
                        float drag = Mathf.Max(-1f, -.5f * density * area / body.mass * dt);
                        scale += drag / dt;
                        turnScale += drag / dt;
                    }
                    if (most != 0f && speed > limit)
                    {
                        float change = (most - speed) / dt;
                        if (limitDelta != 0f) change = Mathf.Max(change, -limitDelta / dt);
                        linear += velocity.normalized * (change * SourceBsp.Units);
                    }
                    if (spinLimit != 0f && spinSpeed > spinLimit)
                        angular += spin.normalized * ((spinLimit - spinSpeed) / dt * Mathf.Deg2Rad);
                    // the sdk adds (scale - 1) as a rate per second here. written like it is a multiplier, is not one.
                    if (linearScale != 1f) scale = (scale + 1f) * linearScale - 1f;
                    if (spinScale != 1f) turnScale = (turnScale + 1f) * spinScale - 1f;
                    linear += velocity * scale;
                    angular += spin * turnScale;
                }
                if (linear != Vector3.zero) body.AddForce(linear, ForceMode.Acceleration);
                if (angular != Vector3.zero) body.AddTorque(angular, ForceMode.Acceleration);
            }

            private static float Area(Vector3 size) => (size.x * size.y + size.y * size.z + size.z * size.x) / 3f;
        }

        // server/triggers.cpp:4227-4315 CTriggerPlayerMovement.
        internal sealed class MovementTrigger : Logic
        {
            private const uint AutoDuck = 0x800;

            internal override void Touch(GameObject other, bool player)
            {
                // the other flag turns off step up and stick to ground help. gorillas never had that.
                if (player && HasFlag(AutoDuck)) SourcePlayerRules.Ducking.Add(this);
            }

            internal override void EndTouch(GameObject other, bool player) { if (player) SourcePlayerRules.Ducking.Remove(this); }
            internal override void Removed() => SourcePlayerRules.Ducking.Remove(this);
        }

        // server/hl2/hl2_triggers.cpp:470-800. the "do not swim to the edge of the map" fish.
        internal sealed class WateryDeath : Logic
        {
            private const float NextBite = .3f, PainStep = 2f, MaxPain = 15f;
            private readonly Dictionary<GameObject, float> bites = new();
            private readonly List<GameObject> due = new();
            private readonly List<GameObject> leeches = new();
            private AudioSource chew, churn;
            private float pain;
            internal int Leeches => leeches.Count;
            internal float Pain => pain;

            internal override void Touch(GameObject other, bool player)
            {
                pain = 0f;
                bites[other] = Time.time + NextBite;
                if (!player) return;
                chew ??= Map.LoopSound("coast.leech_bites_loop", other.transform);
                churn ??= Map.LoopSound("coast.leech_water_churn_loop", other.transform);
                if (leeches.Count > 0 || Map.visualGeometry == null) return;
                for (int i = 0; i < 12; i++)
                {
                    const string model = "models/leech.mdl";
                    var leech = Map.visualGeometry.SpawnModel(model, 0, other.transform.position,
                        Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                    if (!leech) return;
                    SourceCollision.DisableShadows(leech);
                    var rig = Map.visualGeometry.Rig(leech, model, 0);
                    if (rig)
                    {
                        rig.Play(rig.Data.SequenceName(i <= 8 ? i % 4 : i % 4 + 4), UnityEngine.Random.Range(.5f, 1.5f));
                        rig.Seek(UnityEngine.Random.Range(0f, .9f));
                    }
                    leech.SetActive(false);
                    leeches.Add(leech);
                }
            }

            internal override void EndTouch(GameObject other, bool player)
            {
                bites.Remove(other);
                if (player) CallOff();
            }

            internal override void Tick()
            {
                if (leeches.Count == 0) return;
                var eye = Map.PlayerEye;
                if (!eye) return;
                bool under = Map.WaterPhysics == null || Map.WaterPhysics.Contains(eye.position);
                foreach (var leech in leeches)
                {
                    if (!leech) continue;
                    leech.SetActive(under);
                    leech.transform.position = eye.position;
                }
            }

            internal override void FixedTick()
            {
                if (bites.Count == 0) return;
                due.Clear();
                foreach (var (other, at) in bites) if (!other || Time.time > at) due.Add(other);
                foreach (var other in due)
                {
                    if (!other)
                    {
                        bites.Remove(other);
                        continue;
                    }
                    bites[other] = Time.time + NextBite;
                    if (Map.IsLocalPlayer(other))
                    {
                        pain = Mathf.Min(pain + PainStep, MaxPain);
                        GoldSrc.GameBindings.Hurt(other, pain);
                        continue;
                    }
                    pain = MaxPain;
                    var npc = other.GetComponentInParent<GNPC>();
                    if (npc) { if (!npc.IsDead) npc.TakeDamage(pain); }
                    else if (other.TryGetComponent<Collider>(out var shape) && Map.CanHurt(shape)) Map.HurtMapActor(shape, pain, other);
                }
            }

            private void CallOff()
            {
                foreach (var leech in leeches) if (leech) Destroy(leech);
                leeches.Clear();
                if (chew) Destroy(chew.gameObject);
                if (churn) Destroy(churn.gameObject);
                chew = churn = null;
            }

            internal override void Removed() => CallOff();
        }

        // server/hl2/hl2_triggers.cpp:16-330 CTriggerWeaponDissolve.
        internal sealed class WeaponDissolve : Logic
        {
            private readonly List<Actor> weapons = new();
            private readonly List<(MapBeam Beam, Vector3 From, Transform To, float Start, float End)> beams = new();
            private readonly List<Actor> conduits = new();
            private AudioSource hum;
            private float next;
            private bool done;
            internal int Dissolved { get; private set; }

            internal override void Activate()
            {
                conduits.AddRange(Map.FindAll(Keys.Get("emittername")));
                next = Time.time + .1f;
            }

            internal override void Touch(GameObject other, bool player)
            {
                if (player || Map.ActorOf(other) is not { } weapon || weapons.Contains(weapon) ||
                    !weapon.Entity.Kind.StartsWith("weapon_", StringComparison.Ordinal)) return;
                weapons.Add(weapon);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input != "stopsound") return false;
                if (hum) Destroy(hum.gameObject);
                return true;
            }

            internal override void Tick()
            {
                for (int i = beams.Count - 1; i >= 0; i--)
                {
                    var (beam, from, to, start, end) = beams[i];
                    if (!to || Time.time >= end)
                    {
                        beam.Remove();
                        beams.RemoveAt(i);
                    }
                    else beam.Points(from, to.position);
                }
                if (done || Time.time < next) return;
                next = Time.time + .1f;
                weapons.RemoveAll(gun => gun.Removed || !gun.Object);
                foreach (var gun in weapons)
                {
                    if (gun.Entity.Kind == "weapon_physcannon")
                    {
                        // the gravity gun waits for the others to be gone, then everything zaps it at once.
                        if (weapons.Count > 1) continue;
                        foreach (var conduit in conduits) if (conduit.Object) Zap(conduit.Object.transform.position, gun, 4f);
                        Fire("OnChargingPhyscannon");
                        Hum();
                        done = true;
                        return;
                    }
                    float life = UnityEngine.Random.Range(2.5f, 4f);
                    Zap(Nearest(gun), gun, life);
                    Fire("OnDissolveWeapon");
                    Map.MapSound("WeaponDissolve.Dissolve", gun.Object.transform.position, gun.Object);
                    Hum();
                    Dissolved++;
                    weapons.Remove(gun);
                    SourceGameHooks.Dissolve(gun.Object, life);
                    float until = Time.time + life;
                    var map = Map;
                    map.Chore(() =>
                    {
                        if (gun.Removed) return false;
                        if (Time.time < until) return true;
                        map.RemoveActor(gun, null);
                        return false;
                    });
                    next = Time.time + UnityEngine.Random.Range(.5f, 1.5f);
                    return;
                }
            }

            private void Hum()
            {
                if (hum) Destroy(hum.gameObject);
                hum = Map.MapSound("WeaponDissolve.Beam", Pose.position, Actor.Object);
            }

            private Vector3 Nearest(Actor gun)
            {
                Vector3 best = Vector3.zero;
                float closest = float.MaxValue;
                foreach (var conduit in conduits)
                {
                    if (!conduit.Object) continue;
                    float distance = (conduit.Object.transform.position - gun.Object.transform.position).sqrMagnitude;
                    if (distance >= closest) continue;
                    closest = distance;
                    best = conduit.Object.transform.position;
                }
                return best;
            }

            private void Zap(Vector3 from, Actor gun, float life)
            {
                var beam = new MapBeam(Map, "sprites/lgtning", Color.white, 16f, 4f);
                beam.Noise(8f);
                beam.Points(from, gun.Object.transform.position);
                beams.Add((beam, from, gun.Object.transform, Time.time, Time.time + life));
            }

            internal override void Removed()
            {
                foreach (var entry in beams) entry.Beam.Remove();
                beams.Clear();
            }
        }

        // CTriggerWeaponStrip throws the guns on the floor. ours live in the suit, so a real gravity gun gets dropped in their place.
        // the citadel will not open its door until it has zapped one.
        private void DropStrippedWeapons(Actor trigger, GameObject player)
        {
            string held = SourceGameHooks.StripWeapons();
            string kill = trigger.Entity.Keys.Get("KillWeapons");
            if (kill.Equals("yes", StringComparison.OrdinalIgnoreCase) || kill == "1") return;
            foreach (string kind in new[] { "weapon_physcannon", held })
            {
                if (string.IsNullOrEmpty(kind) || actors.Exists(other => other.Stripped && !other.Removed && other.Entity.Kind == kind)) continue;
                string model = PickupModel(kind);
                var gun = visualGeometry?.SpawnModel(model, 0, player.transform.position, player.transform.rotation, true);
                if (!gun) gun = new GameObject(kind, typeof(BoxCollider));
                gun.transform.SetParent(transform, true);
                gun.transform.position = player.transform.position;
                if (gun.TryGetComponent<BoxCollider>(out var box) && !gun.GetComponent<MeshFilter>()) box.size = Vector3.one * .2f;
                var body = gun.AddComponent<Rigidbody>();
                var actor = Add(SourceBsp.ReadEntities($"{{ \"classname\" \"{kind}\" \"model\" \"{model}\" }}")[0], gun);
                actor.Stripped = true;
                actor.Pickup = null; // it is still in the suit, this one is for show.
                WaterPhysics?.Configure(body, actor.Entity);
                FilterContacts(gun, SourceMask.Physics, actor);
                foreach (var shape in gun.GetComponents<Collider>())
                    foreach (var own in player.GetComponentsInParent<Collider>())
                        if (!shape.isTrigger) Physics.IgnoreCollision(shape, own);
            }
        }

        // server/point_playermoveconstraint.cpp.
        internal sealed class MoveConstraint : Logic
        {
            private float nextCheck;
            internal bool On { get; private set; }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input is not ("turnon" or "turnoff")) return false;
                if (input == "turnoff") LetGo();
                else if (Map.Player)
                {
                    On = true;
                    nextCheck = Time.time + .1f;
                    SourcePlayerRules.Center = Pose.position;
                    SourcePlayerRules.Radius = Number("radius") * SourceBsp.Units;
                    SourcePlayerRules.Width = Number("width") * SourceBsp.Units;
                    SourcePlayerRules.Factor = Number("speedfactor");
                }
                return true;
            }

            private static Vector3 Feet(GameObject player) => player.TryGetComponent<Collider>(out var hull)
                ? new Vector3(hull.bounds.center.x, hull.bounds.min.y, hull.bounds.center.z) : player.transform.position;

            internal override void FixedTick()
            {
                if (!On || !Map.Player) return;
                Vector3 feet = Feet(Map.Player), away = feet - SourcePlayerRules.Center;
                SourceGameHooks.SlowGorilla(away.normalized, SourcePlayerRules.SpeedScale(feet, away));
                if (Time.time < nextCheck) return;
                nextCheck = Time.time + .1f;
                if (away.magnitude <= SourcePlayerRules.Radius) return;
                var player = Map.Player;
                LetGo();
                Fire("OnConstraintBroken", player);
            }

            private void LetGo()
            {
                if (On) SourcePlayerRules.Radius = 0f;
                On = false;
            }

            internal override void Removed() => LetGo();
        }
    }
}
