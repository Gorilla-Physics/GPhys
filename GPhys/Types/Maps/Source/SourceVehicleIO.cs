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
using System.Linq;
using GPhys.Abstracts;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private static Logic VehicleLogic(string kind) => kind switch
        {
            "prop_vehicle_apc" => new Apc(),
            "prop_vehicle_crane" => new Crane(),
            "prop_vehicle_airboat" => new Car(),
            "prop_vehicle_prisoner_pod" or "prop_vehicle_choreo_generic" => new Pod(),
            "prop_coreball" => new CoreBall(),
            "phys_magnet" => new Magnet(),
            "npc_vehicledriver" => new VehicleDriver(),
            "npc_apcdriver" => new ApcDriver(),
            "npc_cranedriver" => new CraneDriver(),
            "func_tanktrain" => new TankTrain(),
            _ => null
        };

        internal static bool IsTrackTrain(string kind) => kind is "func_tracktrain" or "func_tanktrain";

        // tanktrain.cpp. a tracktrain that only minds explosives.
        internal sealed class TankTrain : Logic
        {
            private float health;
            internal override bool TakesHits => Alive && health > 0f;
            internal override void Spawn() => health = Number("health");
            internal override bool Hurt(float damage, Hit kind, Vector3 from, GameObject attacker)
            {
                if (kind != Hit.Blast || health <= 0f) return false;
                health -= damage;
                if (health <= 0f) Fire("OnDeath", attacker);
                return true;
            }
        }

        // vehicles look down source +y, which is plain unity forward for our props. lucky us.
        // hl2/vehicle_apc.cpp driven by scripts/vehicles/apc_npc.txt.
        internal sealed class Apc : Logic
        {
            internal const float RocketFar = 5500f, RocketNear = 1250f, GunFar = 1250f;
            internal const float TopSpeed = 35f * 17.6f, SteerDegrees = 60f;
            private const float Mass = 800f, WheelMass = 100f, WheelRadius = 28f, Horsepower = 350f, FullHealth = 750f;
            private const int BurstSize = 10, SalvoSize = 5, SmokeTrails = 4, Chunks = 5;
            private static readonly string[] Corners = { "fl", "fr", "rl", "rr" };
            private static readonly float[] Sides = { .966f, .866f, .5f, -.5f, -.866f, -.966f };
            private readonly WheelCollider[] wheels = new WheelCollider[4];
            private readonly float[] spins = new float[4];
            private SourceRig rig;
            private Rigidbody body;
            private float health = FullHealth, gunTime, rocketTime, dangerTime, stateTime, lastSpeed = -1f, steerPose;
            private int burst = BurstSize, salvo = SalvoSize, side, trails;
            private Vector3 barrel;
            private Transform rocketTarget, specific;
            private AudioSource engine;
            private Noise noise;
            private int gear;
            private bool skidding;
            private AudioSource skid;
            private bool handbrake = true, off, dying;

            internal float Throttle, Steering;
            internal bool Braking = true;
            internal Mob Driver;
            internal Rigidbody Body => body;
            internal float CurrentHealth => health;
            internal bool Working => Alive && !dying;
            internal string Pointing => rig ? $"yaw {rig.GetPose("vehicle_weapon_yaw"):0.0} pitch {rig.GetPose("vehicle_weapon_pitch"):0.0} barrel {barrel}" : "no rig";
            internal bool InCone { get; private set; }
            internal bool GunReady => Time.time >= gunTime - .1f;
            internal bool RocketReady => Time.time >= rocketTime - .1f;
            // valve let the mapper drive this one as a plain jeep. no guns, no health, just a big truck.
            private bool Truck => Kind == "prop_vehicle_jeep";
            internal override bool TakesHits => Working && !Truck;
            internal Vector3 Eyes
            {
                get
                {
                    var box = Shape();
                    return new Vector3(box.center.x, box.max.y, box.center.z);
                }
            }

            private Bounds Shape()
            {
                var box = new Bounds(Pose.position + Vector3.up * (40f * SourceBsp.Units), Vector3.zero);
                foreach (var part in Pose.GetComponentsInChildren<Collider>()) if (part is not WheelCollider && part.enabled) box.Encapsulate(part.bounds);
                return box;
            }

            internal override void Activate()
            {
                float u = SourceBsp.Units;
                rig = Map.visualGeometry?.Rig(Actor.Object, Keys.Get("model"), (int)Number("skin"));
                foreach (var part in Pose.GetComponentsInChildren<MeshCollider>()) part.convex = true;
                body = Pose.GetComponent<Rigidbody>();
                if (!body) body = Pose.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = false;
                body.mass = Mass + WheelMass * 4f;
                SourceVehicleClips.AddVehicle(body);
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.centerOfMass = Vector3.up * (WheelRadius * .5f * u);
                for (int i = 0; i < 4; i++)
                {
                    var bone = rig ? rig.Attachment("wheel_" + Corners[i]) : null;
                    Vector3 at = bone ? Pose.InverseTransformPoint(bone.position)
                        : new Vector3(i % 2 == 0 ? -53f : 53f, WheelRadius, i < 2 ? 67f : -76f) * u;
                    var obj = new GameObject("wheel " + Corners[i]);
                    obj.transform.SetParent(Pose, false);
                    const float travel = 16f;
                    obj.transform.localPosition = at + Vector3.up * (travel * .5f * u);
                    var wheel = wheels[i] = obj.AddComponent<WheelCollider>();
                    wheel.radius = WheelRadius * u;
                    wheel.mass = WheelMass;
                    wheel.suspensionDistance = travel * u;
                    wheel.suspensionSpring = new JointSpring { spring = 80f * Mass, damper = 4f * Mass, targetPosition = .5f };
                    var grip = wheel.sidewaysFriction;
                    grip.stiffness = 1.6f;
                    wheel.sidewaysFriction = grip;
                    grip = wheel.forwardFriction;
                    grip.stiffness = 1.6f;
                    wheel.forwardFriction = grip;
                }
                if (!rig) return;
                Aim(0f, 90f);
                rig.Pose();
                if (rig.Attachment("muzzle") is { } muzzle && rig.Attachment("gun_def") is { } rest)
                    barrel = ToSource(rest.InverseTransformPoint(muzzle.position));
            }

            private static Vector3 ToSource(Vector3 local) => new Vector3(local.x, local.z, local.y) / SourceBsp.Units;

            private void Aim(float pitch, float yaw)
            {
                rig.SetPose("vehicle_weapon_pitch", pitch);
                rig.SetPose("vehicle_weapon_yaw", yaw);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "lock": case "unlock": return true;
                    case "destroy" when !Truck:
                        Hurt(health, Hit.Blast, Pose.position, activator);
                        return true;
                    case "firemissileat":
                        var target = Map.FindTarget(parameter, activator, caller);
                        if (target == null) Log.Warn($"[Source] apc {Keys.Get("targetname")} has nothing called '{parameter}' to shoot at.");
                        else specific = BodyObject(target).transform;
                        return true;
                    case "handbrakeon": handbrake = true; return true;
                    case "handbrakeoff": handbrake = false; return true;
                    case "turnoff": off = true; return true;
                    case "turnon": off = false; return true;
                    // the door is always locked. the noise is the whole feature.
                    case "use":
                        if (activator && Map.IsLocalPlayer(activator)) Map.MapSound("combine.door_lock", Pose.position, Pose.gameObject);
                        return true;
                    default: return false;
                }
            }

            internal override bool Hurt(float damage, Hit kind, Vector3 from, GameObject attacker)
            {
                if (Truck || dying || health <= 0f) return false;
                Fire("OnDamaged", attacker);
                if (attacker && Map.IsLocalPlayer(attacker)) Fire("OnDamagedByPlayer", attacker);
                if (kind != Hit.Blast) return false;
                float before = health;
                health -= damage;
                if (health <= 0f)
                {
                    health = 0f;
                    Die(attacker);
                    return true;
                }
                if (Crossed(before, SmokeTrails)) Damaged();
                if (Crossed(before, Chunks))
                {
                    Bang(from, 500f);
                    Chunk(from, -40f, 0f);
                }
                return true;
            }

            private bool Crossed(float before, int steps) => (int)(before / FullHealth * steps) != (int)(health / FullHealth * steps);

            private void Bang(Vector3 at, float magnitude)
            {
                Map.Boom(at, magnitude);
                SourceGameHooks.Shake(at, 25f, 150f, 1f, 750f * SourceBsp.Units);
            }

            private void Damaged()
            {
                var spot = rig ? rig.Attachment("damage" + trails) : null;
                Bang(spot ? spot.position : Shape().center, 500f);
                if (trails == SmokeTrails) return;
                trails++;
                // HL2: five seconds of grey puffs. the ep2 engine fire does the same job and tells you more, so it gets first pick.
                var blaze = Map.Effect("burning_engine_01");
                if (blaze != null)
                {
                    blaze.Follow(0, spot ? spot : Pose, true);
                    Map.Chore(() =>
                    {
                        if (Alive && Pose) return true;
                        blaze.Stop();
                        return false;
                    });
                    return;
                }
                Pulse puffs = default;
                float until = Time.time + 5f;
                Map.Chore(() =>
                {
                    if (!Alive || Time.time >= until) return false;
                    float dt = Time.fixedDeltaTime;
                    while (puffs.Next(ref dt, 4f))
                    {
                        var puff = Map.AddPuff("particle/particle_smokegrenade", spot ? spot.position : Shape().center, false);
                        puff.Velocity = Random.insideUnitSphere * 16f + Vector3.up * 16f;
                        puff.Die = 5f;
                        puff.StartSize = 32f;
                        puff.EndSize = 64f;
                        puff.StartAlpha = .5f;
                        puff.Color = new Color(.65f, .65f, .65f);
                    }
                    return true;
                });
            }

            private void Chunk(Vector3 at, float low, float high)
            {
                var gib = Map.visualGeometry?.SpawnModel($"models/gibs/helicopter_brokenpiece_0{Random.Range(1, 4)}.mdl", 0, at, Random.rotation, true);
                if (!gib) return;
                gib.transform.SetParent(Map.transform, true);
                Vector3 way = Quaternion.Euler(Random.Range(low, high), Random.Range(0f, 360f), 0f) * Vector3.forward;
                var chunk = Loose(gib, way * (Random.Range(300f, 900f) * SourceBsp.Units) + body.linearVelocity, 180f);
                foreach (var part in gib.GetComponentsInChildren<Collider>())
                    foreach (var mine in Pose.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(part, mine);
                float life = Random.Range(6f, 8f), next = 0f;
                Destroy(gib, life);
                Map.Chore(() =>
                {
                    if (!chunk) return false;
                    if (Time.time < next || !HL2FXLibrary.Ready) return true;
                    next = Time.time + .1f;
                    HL2FXLibrary.Instance.Fire(chunk.worldCenterOfMass, 24f, .5f, true, true, false);
                    return true;
                });
            }

            private static Rigidbody Loose(GameObject obj, Vector3 velocity, float spin)
            {
                foreach (var part in obj.GetComponentsInChildren<MeshCollider>()) part.convex = true;
                var loose = obj.GetComponent<Rigidbody>();
                if (!loose) loose = obj.AddComponent<Rigidbody>();
                loose.isKinematic = false;
                loose.linearVelocity = velocity;
                loose.angularVelocity = Random.insideUnitSphere * (spin * Mathf.Deg2Rad);
                return loose;
            }

            private void Die(GameObject attacker)
            {
                dying = true;
                Throttle = Steering = 0f;
                Fire("OnDeath", attacker);
                var box = Shape();
                Vector3 at = box.center;
                for (int i = 0; i < 5; i++)
                {
                    at = new Vector3(Random.Range(box.min.x, box.max.x), Random.Range(box.min.y, box.max.y), Random.Range(box.min.z, box.max.z));
                    float wait = Time.time + Random.value;
                    Vector3 spot = at;
                    Map.Chore(() =>
                    {
                        if (Time.time < wait) return true;
                        Map.Boom(spot, 100f);
                        return false;
                    });
                }
                for (int i = Random.Range(1, 5); i > 0; i--) Chunk(at, -20f, 20f);
                SourceGameHooks.Shake(at, 25f, 150f, 1f, 750f * SourceBsp.Units);
                Map.Input(Actor, "Ignite", "", attacker);
                salvo = 4;
                rocketTime = Time.time;
            }

            internal override void Tick()
            {
                if (dying)
                {
                    LastVolley();
                    return;
                }
                Sound();
                if (!rig) return;
                rig.SetPose("vehicle_steer", steerPose);
                for (int i = 0; i < 4; i++)
                {
                    var wheel = wheels[i];
                    wheel.GetWorldPose(out var at, out _);
                    float drop = wheel.transform.InverseTransformPoint(at).y / wheel.suspensionDistance;
                    rig.SetPose($"vehicle_wheel_{Corners[i]}_height", 1f + 2f * drop);
                    spins[i] = Mathf.Repeat(spins[i] + wheel.rpm * 6f * Time.deltaTime, 360f);
                    rig.SetPose($"vehicle_wheel_{Corners[i]}_spin", spins[i]);
                }
            }

            internal override void FixedTick()
            {
                if (!body || body.isKinematic || dying && !Alive) return;
                float speed = Vector3.Dot(body.linearVelocity, Pose.forward) / SourceBsp.Units;
                float throttle = off || Driver == null ? 0f : Throttle, weight = body.mass * -Physics.gravity.y;
                bool brake = Braking || Driver == null || handbrake && throttle == 0f;
                if (throttle > 0f && speed >= TopSpeed || throttle < 0f && speed <= -25f * 17.6f) throttle = 0f;
                // HL2: the gearbox is just engine power over speed here, capped by what the tyres hold.
                float force = Mathf.Min(Horsepower * 745.7f / Mathf.Max(1f, body.linearVelocity.magnitude), weight * .8f) * throttle;
                for (int i = 0; i < 4; i++)
                {
                    bool front = i < 2;
                    wheels[i].steerAngle = front ? Mathf.Clamp(Steering, -1f, 1f) * SteerDegrees : 0f;
                    wheels[i].motorTorque = brake ? 0f : force * wheels[i].radius * (front ? .4f : .1f);
                    wheels[i].brakeTorque = brake ? weight * wheels[i].radius * .5f : 0f;
                }
                steerPose = .8f * steerPose + .2f * Mathf.Clamp(Steering, -1f, 1f);
                Stabilize(0);
                Stabilize(2);
                Tyres(Mathf.Abs(speed));
                if (Driver == null || Time.time < dangerTime || Mathf.Abs(speed) < 1f) return;
                dangerTime = Time.time + .3f;
                float u = SourceBsp.Units;
                Map.InsertAiSound(Pose.position + Pose.forward * (600f * u), DangerSound, 400f, .1f, Pose);
                Map.InsertAiSound(Pose.position + Quaternion.AngleAxis(20f, Pose.up) * Pose.forward * (400f * u), DangerSound, 400f, .1f, Pose);
                Map.InsertAiSound(Pose.position + Quaternion.AngleAxis(-20f, Pose.up) * Pose.forward * (400f * u), DangerSound, 400f, .1f, Pose);
            }

            // vehicle_baseserver.cpp SoundState_ChooseState, minus water and turbo. gear 0 and 1 idle, gear 2 roars.
            private enum Noise { None, Start, Idle, Reverse, Gear0, Gear1, Gear2, Resume0, Resume1, Resume2, Slowdown, Shutdown }

            private static (string Sound, float Least) Script(Noise state) => state switch
            {
                Noise.Start => ("apc_engine_start", 0f),
                Noise.Reverse => ("apc_firstgear", .7f),
                Noise.Gear0 or Noise.Gear1 or Noise.Resume0 or Noise.Resume1 => ("apc_engine_idle", .2f),
                Noise.Gear2 => ("apc_firstgear", 1f),
                Noise.Resume2 => ("apc_firstgear_resume", 2.5f),
                Noise.Shutdown => ("apc_engine_stop", 0f),
                _ => ("apc_engine_idle", 0f)
            };

            private void Sound()
            {
                float speed = body ? Mathf.Abs(Vector3.Dot(body.linearVelocity, Pose.forward)) / SourceBsp.Units : 0f;
                bool down = Throttle != 0f && !Braking, back = Throttle < 0f && !Braking;
                float share = speed / TopSpeed;
                gear = back ? 0 : share > .2f ? 2 : share > .1f ? 1 : 0;
                bool crashed = noise is >= Noise.Reverse and <= Noise.Slowdown && Crash(speed);
                var next = crashed ? Noise.Idle : Next(down, back);
                if (next == noise) return;
                noise = next;
                stateTime = Time.time;
                if (noise == Noise.Idle) lastSpeed = -1f;
                if (engine) Destroy(engine.gameObject);
                engine = null;
                string sound = Script(noise).Sound;
                if (noise == Noise.Slowdown) sound = gear < 2 ? "apc_throttleoff_slowspeed" : "apc_throttleoff_fastspeed";
                if (noise == Noise.Shutdown) Map.MapSound(sound, Pose.position, Pose.gameObject);
                else if (noise != Noise.None) engine = Map.LoopSound(sound, Pose);
            }

            private Noise Next(bool down, bool back)
            {
                if (Driver == null || off) return noise is Noise.None or Noise.Shutdown ? noise : Noise.Shutdown;
                bool settled = Time.time - stateTime > Script(noise).Least;
                var forward = gear switch { 0 => Noise.Gear0, 1 => Noise.Gear1, _ => Noise.Gear2 };
                var resume = back ? Noise.Reverse : gear switch { 0 => Noise.Resume0, 1 => Noise.Resume1, _ => Noise.Resume2 };
                if (back && forward == Noise.Gear0) forward = Noise.Reverse;
                return noise switch
                {
                    Noise.None or Noise.Shutdown => Noise.Start,
                    Noise.Start when settled || down => Noise.Idle,
                    Noise.Idle when settled && down => back ? Noise.Reverse : Noise.Gear0,
                    Noise.Gear0 or Noise.Resume0 when settled && !down || back => Noise.Idle,
                    Noise.Gear0 or Noise.Resume0 when gear > 0 => Noise.Gear1,
                    Noise.Gear1 or Noise.Resume1 when settled && !down => Noise.Slowdown,
                    Noise.Gear1 or Noise.Resume1 when gear != 1 => forward,
                    Noise.Gear2 or Noise.Resume2 when settled && !down => Noise.Slowdown,
                    Noise.Gear2 or Noise.Resume2 when settled && gear != 2 => forward,
                    Noise.Reverse when settled && !back => Noise.Slowdown,
                    Noise.Slowdown when down => resume,
                    Noise.Slowdown when gear == 0 => Noise.Idle,
                    _ => noise
                };
            }

            // PlayCrashSound. losing 250 units of speed in one go means something was in the way.
            private bool Crash(float speed)
            {
                float lost = lastSpeed > speed ? lastSpeed - speed : 0f, before = Mathf.Abs(lastSpeed);
                lastSpeed = speed;
                string sound = gear <= 1 && lost > 250f && before > 350f ? "ATV_impact_medium" :
                    lost > 350f && before > 450f ? "ATV_impact_heavy" : lost > 250f && before > 350f ? "ATV_impact_medium" : null;
                if (sound == null) return false;
                Map.MapSound(sound, Pose.position, Pose.gameObject);
                return true;
            }

            // stabilizerConstant 110. keeps an axle from leaning like a drunk.
            private void Stabilize(int left)
            {
                float a = Squash(wheels[left]), b = Squash(wheels[left + 1]), push = (a - b) * 110f * Mass;
                if (a > 0f) body.AddForceAtPosition(Pose.up * push, wheels[left].transform.position);
                if (b > 0f) body.AddForceAtPosition(-Pose.up * push, wheels[left + 1].transform.position);
            }

            private static float Squash(WheelCollider wheel)
            {
                if (!wheel.isGrounded) return 0f;
                wheel.GetWorldPose(out var at, out _);
                return wheel.suspensionDistance + wheel.transform.InverseTransformPoint(at).y;
            }

            private void Tyres(float speed)
            {
                float slide = 0f;
                foreach (var wheel in wheels)
                    if (wheel.isGrounded)
                        slide = Mathf.Max(slide, Mathf.Abs(Vector3.Dot(body.GetPointVelocity(wheel.transform.position), Quaternion.AngleAxis(wheel.steerAngle, Pose.up) * Pose.right)) / SourceBsp.Units);
                const float least = 10f;
                float limit = skidding ? least : speed * .15f;
                if (limit < least) limit = Mathf.Lerp(least * 8f, least, speed / (least / .15f));
                bool now = slide > limit && Driver != null && !off;
                if (now && !skidding) skid = Map.LoopSound("ATV_skid_normalfriction", Pose);
                else if (!now && skid) Destroy(skid.gameObject);
                skidding = now;
                if (Driver == null || off) return;
                // WheelDust. bigger clouds the faster it goes.
                float size = now ? 1f : Mathf.InverseLerp(5f, TopSpeed / 17.6f, speed / 17.6f);
                if (size <= 0f || Map.PuffCount("particle/particle_smokegrenade") > 400) return;
                foreach (var wheel in wheels)
                {
                    if (!wheel.GetGroundHit(out var ground)) continue;
                    Vector3 around = new Vector3(Random.Range(-16f, 16f), 0f, Random.Range(-16f, 16f)) * (size * SourceBsp.Units);
                    var puff = Map.AddPuff("particle/particle_smokegrenade", ground.point + around, false);
                    puff.Velocity = Random.onUnitSphere + Vector3.up * (Random.Range(16f, 32f) * size * 2f);
                    puff.Die = Random.Range(.25f, .5f);
                    puff.StartSize = Random.Range(16f, 24f) * size;
                    puff.EndSize = Random.Range(32f, 48f) * size;
                    puff.StartAlpha = Random.Range(64f, 128f) * size / 255f;
                    // HL2: tinted by the light where it lands. ours just goes with dusty brown.
                    float shade = Random.Range(100f, 150f) / 255f * .7f;
                    puff.Color = new Color(shade + 16f / 255f, shade + 8f / 255f, shade);
                    puff.Roll = Random.Range(0f, 360f);
                    puff.Spin = Random.Range(-2f, 2f) * Mathf.Rad2Deg;
                }
            }

            // AimPrimaryWeapon. the usual turret trig with the barrel sitting off center.
            internal void AimGun(Vector3 world)
            {
                InCone = false;
                if (!rig || rig.Attachment("gun_base") is not { } mount) return;
                Vector3 target = ToSource(mount.InverseTransformPoint(world));
                float square = target.sqrMagnitude, flat = target.x * target.x + target.y * target.y;
                if (square <= barrel.sqrMagnitude) return;
                float yaw = (Mathf.Atan2(target.y, target.x) + Mathf.Atan2(barrel.y, Mathf.Sqrt(square - barrel.y * barrel.y))) * Mathf.Rad2Deg;
                float pitch = -(Mathf.Atan2(target.z, Mathf.Sqrt(flat)) + Mathf.Atan2(-barrel.z, Mathf.Sqrt(square - barrel.z * barrel.z))) * Mathf.Rad2Deg;
                Aim(pitch, yaw);
                InCone = Mathf.Abs(rig.GetPose("vehicle_weapon_pitch") - pitch) < .01f && Mathf.Abs(Mathf.DeltaAngle(rig.GetPose("vehicle_weapon_yaw"), yaw)) < .01f;
            }

            internal void AimRockets(Transform target) => rocketTarget = target;

            internal void FireGun()
            {
                if (Truck || dying || Time.time < gunTime) return;
                if (--burst > 0) gunTime = Time.time + .075f;
                else
                {
                    burst = BurstSize;
                    gunTime = Time.time + 2f;
                }
                var muzzle = rig ? rig.Attachment("muzzle") : null;
                if (!muzzle) return;
                rig.Pose();
                Vector3 end = Map.FireMapBullet(muzzle.position, muzzle.right, .06976f, 3f, 3f, Pose, 8192f, Pose);
                SourceGameHooks.ChopperTracer(muzzle.position, end);
                SourceGameHooks.MuzzleFlash(muzzle, muzzle.right, true);
                Map.MapSound("Weapon_AR2.Single", muzzle.position, Pose.gameObject);
            }

            private Vector3 RocketOrigin => rig && rig.Attachment("cannon_muzzle") is { } tube ? tube.position : Eyes;

            internal void FireRocket()
            {
                if (Truck || dying || Time.time < rocketTime) return;
                if (--salvo > 0) rocketTime = Time.time + 1.5f;
                else
                {
                    salvo = SalvoSize;
                    rocketTime = Time.time + Random.Range(3f, 4f);
                }
                Vector3 way = Vector3.Cross(Pose.forward, Vector3.up) * Sides[side];
                way.y = 1f;
                side = (side + 1) % Sides.Length;
                Missile(RocketOrigin, way.normalized * (800f * SourceBsp.Units));
                Map.MapSound("PropAPC.FireRocket", RocketOrigin, Pose.gameObject);
                Fire("OnFiredMissile", Actor.Object);
            }

            private void LastVolley()
            {
                if (Time.time < rocketTime) return;
                Vector3 way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y);
                float fuse = Time.time + Random.Range(.3f, .5f);
                bool auger = Random.value >= .3f;
                if (auger) fuse += Random.Range(1f, 2f);
                float wild = Random.Range(0f, 360f), tight = Random.Range(400f, 900f);
                // ExplodeDelay pops on time, AugerDelay corkscrews first.
                Map.FireMissile(RocketOrigin, way * (800f * Random.Range(.75f, 1.25f) * SourceBsp.Units), 15f, 100f, Pose.gameObject, (_, velocity) =>
                {
                    if (Time.time >= fuse) return Vector3.zero;
                    return auger ? Quaternion.AngleAxis(tight * Time.fixedDeltaTime, Quaternion.AngleAxis(wild += 200f * Time.fixedDeltaTime, velocity) * Vector3.up) * velocity : velocity;
                }, () => Time.time >= fuse, Pose);
                rocketTime = Time.time + Random.Range(.166f, .333f);
                if (--salvo <= 0) Corpse();
            }

            private void Corpse()
            {
                for (int i = 1; i <= 6; i++)
                {
                    string model = $"models/combine_apc_destroyed_gib0{i}.mdl";
                    var gib = Map.visualGeometry?.SpawnModel(model, 0, Pose.position, Pose.rotation, true);
                    if (!gib) continue;
                    gib.transform.SetParent(Map.transform, true);
                    var actor = Map.Add(SourceBsp.ReadEntities($"{{ \"classname\" \"prop_physics\" \"model\" \"{model}\" }}")[0], gib);
                    float mass = Mathf.Max(1f, Map.WaterPhysics?.Surfaces.Model(model).Mass ?? 100f);
                    var loose = Loose(gib, body.linearVelocity, 0f);
                    loose.mass = mass;
                    if (mass < 200f)
                    {
                        Vector3 way = loose.worldCenterOfMass - Shape().center;
                        way.y = Mathf.Abs(way.y);
                        loose.linearVelocity += (way.normalized * (100f * Random.Range(150f, 300f) / mass) + Vector3.up * 100f) * SourceBsp.Units;
                        loose.angularVelocity = Random.insideUnitSphere * (500f * Mathf.Deg2Rad);
                    }
                    Map.Input(actor, "Ignite", "", Actor.Object);
                }
                Map.RemoveActor(Actor, Actor.Object);
            }

            // weapon_rpg.cpp CAPCMissile. up over the roof, then down on somebody's head.
            private void Missile(Vector3 from, Vector3 velocity)
            {
                float u = SourceBsp.Units, lit = Time.time + .3f, reached = 0f;
                var chosen = specific;
                specific = null;
                string hint = Keys.Get("missilehint");
                Map.FireMissile(from, velocity, 15f, 100f, Pose.gameObject, (at, going) =>
                {
                    if (Time.time < lit) return going;
                    if (!Alive || dying || !rocketTarget && !chosen) return going.normalized * (800f * u);
                    if (!chosen && hint.Length > 0)
                        chosen = MissileHintTarget(hint, at, going, BodyTarget(rocketTarget), Map.VelocityOf(rocketTarget));
                    var target = chosen ? chosen : rocketTarget;
                    if (!target) return going;
                    Vector3 mark = BodyTarget(target), dot = Lead(at, going.magnitude, mark, Map.VelocityOf(target));
                    float homing = .1f, blend = Time.time - lit, near = 1250f, far = 2250f;
                    if (target.GetComponentInParent<GNPC>() is { } npc && Map.npcActors.TryGetValue(npc, out var known) && IsBullseyeKind(known.Entity.Kind))
                        (homing, dot) = (.125f, mark);
                    else
                    {
                        if (blend > .2f)
                        {
                            if (reached > 0f)
                            {
                                float t = Smooth(Mathf.Clamp01((Time.time - reached) / .2f));
                                homing = Mathf.Lerp(.2f, .025f, t);
                                near = Mathf.Lerp(1000f, near, t);
                                far = Mathf.Lerp(1750f, far, t);
                            }
                            else
                            {
                                (near, far) = (1000f, 1750f);
                                Vector3 away = at - dot;
                                if (away.y > 250f * u)
                                {
                                    float high = Smooth(Mathf.InverseLerp(250f * u, 550f * u, away.y));
                                    away.y = 0f;
                                    if (away.magnitude > 2000f * u)
                                    {
                                        Vector3 ahead = at - away.normalized * (2000f * u);
                                        ahead.y = dot.y;
                                        dot = Vector3.Lerp(dot, ahead, high);
                                    }
                                }
                                else reached = Time.time;
                            }
                        }
                        if (blend > .6f)
                        {
                            float length = Mathf.Clamp(Vector3.Distance(at, mark) / u, near, far);
                            homing = Mathf.Lerp(homing, .01f, Smooth(Mathf.InverseLerp(far, near, length)));
                        }
                        Vector3 toMissile = at - mark, toShooter = RocketOrigin - mark;
                        if (toMissile.x * toShooter.x + toMissile.z * toShooter.z < 0f) homing = 0f;
                    }
                    // SeekThink blends once per 15 ms tick.
                    homing = 1f - Mathf.Pow(1f - homing, Time.fixedDeltaTime / .015f);
                    return (homing * (dot - at).normalized + (1f - homing) * going.normalized).normalized * going.magnitude;
                }, Pose);
            }

            private static float Smooth(float t) => t * t * (3f - 2f * t);

            private static Vector3 Lead(Vector3 from, float speed, Vector3 target, Vector3 velocity)
            {
                velocity.y = 0f;
                Vector3 delta = from - target;
                float a = velocity.sqrMagnitude - speed * speed, b = -2f * Vector3.Dot(delta, velocity), c = delta.sqrMagnitude;
                float inside = b * b - 4f * a * c;
                if (speed <= 0f || inside < 0f || Mathf.Abs(a) < 1e-6f) return target;
                inside = Mathf.Sqrt(inside);
                float t = Mathf.Max((-b + inside) / (2f * a), (-b - inside) / (2f * a));
                return t > 0f ? target + velocity * t : target;
            }

            internal override void Removed()
            {
                if (engine) Destroy(engine.gameObject);
                if (skid) Destroy(skid.gameObject);
            }
        }

        // npc_vehicledriver.cpp. an invisible guy with a road map.
        internal class VehicleDriver : Mob
        {
            protected const uint Inactive = 1 << 16;
            private const uint Teleports = 16;
            protected Apc Ride;
            private Actor corner;
            private float maxSpeed, driverMax, driverMin, nextThink, along, lastThink;
            private Vector3 previous, beforePrevious, wanted;
            private Bend bend, nextBend;
            private bool driving, gun, rockets;
            internal override bool TakesHits => false;
            internal string Aim => $"enemy {(Enemy ? Enemy.name : "none")}, in cone {Ride.InCone}, eyes {Ride.Eyes}, {Ride.Pointing}, player at {Map.Player.transform.position} eyes {Map.EyesOf(Map.Player.transform)} hated {Hates(Map.Player.transform)} view {InView(Map.Player.transform)} seen {Sees(Map.Player.transform)} speed {Ride.Body.linearVelocity} blocked by {(Map.MapTrace(Ride.Eyes, Map.EyesOf(Map.Player.transform), out var wall, Ride.Pose, Pose) ? wall.collider.name : "nothing")}";
            internal bool Driving => driving && corner != null;
            internal string Heading => corner?.Entity.Keys.Get("targetname") ?? "";

            // CVehicleWaypoint
            private sealed class Bend
            {
                private readonly Vector3 a, b, c, d;
                internal readonly float Length;
                internal Bend(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
                {
                    (this.a, this.b, this.c, this.d) = (a, b, c, d);
                    Vector3 last = b;
                    for (int i = 1; i <= 10; i++)
                    {
                        Vector3 next = At(i * .1f);
                        Length += Vector3.Distance(last, next);
                        last = next;
                    }
                }
                internal Vector3 At(float t) => .5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
                internal Vector3 Slope(float t) => .5f * (c - a + 2f * t * (2f * a - 5f * b + 4f * c - d) + 3f * t * t * (3f * b - a - 3f * c + d));
                internal bool Crossing(Bounds box)
                {
                    Vector3 normal = (c - b).normalized;
                    if (normal == Vector3.zero) return true;
                    float reach = Mathf.Abs(normal.x) * box.extents.x + Mathf.Abs(normal.y) * box.extents.y + Mathf.Abs(normal.z) * box.extents.z;
                    return Mathf.Abs(Vector3.Dot(normal, box.center - c)) <= reach;
                }
            }

            internal override void Spawn()
            {
                driverMax = Number("drivermaxspeed", 1f);
                driverMin = Number("driverminspeed");
                ViewCone = -1f;
            }

            internal override void Activate()
            {
                Ride = Map.FindTarget(Keys.Get("vehicle"))?.Logic as Apc;
                if (Ride == null)
                {
                    Log.Warn($"[Source] {Kind} {Keys.Get("targetname")} can't find anything to drive called '{Keys.Get("vehicle")}'.");
                    Map.RemoveActor(Actor, null);
                    return;
                }
                Ride.Driver = this;
                Pose.position = Ride.Eyes;
                if (Keys.Get("target").Length > 0) corner = Map.FindTarget(Keys.Get("target"));
                Recalculate();
            }

            private void Recalculate() => maxSpeed = Apc.TopSpeed * driverMax;

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                TryNumber(parameter, out float number);
                switch (input)
                {
                    case "startforward": Go(); return true;
                    case "stop": maxSpeed = 0f; return true;
                    case "setdriversmaxspeed":
                        driverMax = number;
                        Recalculate();
                        return true;
                    case "setdriversminspeed":
                        driverMin = number;
                        Recalculate();
                        return true;
                    case "startfiring":
                        driving = gun = rockets = true;
                        LookDistance = Mathf.Max(LookDistance, Apc.RocketFar * SourceBsp.Units);
                        return true;
                    case "stopfiring": gun = rockets = false; return true;
                    case "gotopathcorner":
                        var found = Map.FindTarget(parameter, activator, caller);
                        if (found == null)
                        {
                            Log.Warn($"[Source] {Kind} {Keys.Get("targetname")} can't find path '{parameter}'.");
                            return true;
                        }
                        Forget();
                        corner = found;
                        Go();
                        return true;
                    default: return base.Input(input, parameter, activator, caller);
                }
            }

            private void Go()
            {
                driving = true;
                Recalculate();
                Hop();
            }

            protected void Armed() => gun = rockets = true;
            protected virtual bool GunAllowed => gun;
            protected virtual bool RocketsAllowed => rockets;
            protected virtual void Think() { }

            private void Forget() => bend = nextBend = null;

            private Vector3 Middle => Ride.Body ? Ride.Body.worldCenterOfMass + Vector3.up * (26f * SourceBsp.Units) : Ride.Pose.position;

            protected override bool Sees(Transform target) => Map.SeesTarget(Ride.Eyes, Map.EyesOf(target), target, Ride.Pose, Pose);

            internal override void Tick()
            {
                if (!Ride.Alive)
                {
                    Map.RemoveActor(Actor, null);
                    return;
                }
                if (Time.time < nextThink) return;
                nextThink = Time.time + .1f;
                Pose.SetPositionAndRotation(Middle, Ride.Pose.rotation);
                if (!Ride.Working) return;
                Think();
                if (gun || rockets)
                {
                    CheckEnemy();
                    Look();
                    if (Enemy) Shoot();
                }
                if (!driving || Ride.Body.isKinematic || Ride.Pose.GetComponentInParent<Rigidbody>() != Ride.Body)
                {
                    Ride.Braking = true;
                    Ride.Throttle = 0f;
                    lastThink = Time.time;
                    return;
                }
                if (maxSpeed <= 0f || corner == null) Ride.Braking = true;
                else if (Follow()) Drive();
                lastThink = Time.time;
            }

            private void Shoot()
            {
                Vector3 mark = BodyTarget(Enemy);
                Ride.AimGun(mark);
                Ride.AimRockets(Enemy);
                float distance = Vector3.Distance(Pose.position, Enemy.position) / SourceBsp.Units;
                if (!Notices(Enemy)) return;
                if (RocketsAllowed && Ride.RocketReady && distance is >= Apc.RocketNear and <= Apc.RocketFar) Ride.FireRocket();
                else if (GunAllowed && Ride.InCone && distance <= Apc.GunFar) shooting = Time.time + .1f;
            }

            private float shooting;

            // the burst itself is faster than the brain.
            internal override void FixedTick() { if (Time.time < shooting && Ride.Alive) Ride.FireGun(); }

            private Actor After(Actor from) => from == null ? null : Map.FindTarget(from.Entity.Keys.Get("target"));

            private Vector3 Where(Actor at) => at.Object.transform.position;

            private bool Follow()
            {
                if (corner.Removed || !corner.Object)
                {
                    corner = null;
                    return false;
                }
                if (bend == null)
                {
                    previous = beforePrevious = Middle;
                    Vector3 here = Where(corner);
                    (Vector3 post, Vector3 far) = Ahead(corner);
                    bend = new Bend(beforePrevious, previous, here, post);
                    nextBend = new Bend(previous, here, post, far);
                    along = .2f;
                }
                var box = new Bounds(Middle, Vector3.one * (80f * SourceBsp.Units));
                if (bend.Crossing(box) && Reached()) return false;
                if (nextBend != null && nextBend.Crossing(box) && Reached()) return false;
                if (bend == null || nextBend == null) return false;
                var now = along > 1f ? nextBend : bend;
                float speed = Ride.Body.linearVelocity.magnitude;
                along = Mathf.Clamp(along + (Time.time - lastThink) * speed / Mathf.Max(.01f, now.Length), 0f, 2f);
                now = along > 1f ? nextBend : bend;
                float t = along > 1f ? along - 1f : along;
                Vector3 to = now.At(t) - Middle, slope = now.Slope(t);
                float distance = to.magnitude, length = slope.magnitude;
                to.Normalize();
                slope.Normalize();
                Vector3 velocity = distance > length * .75f ? to : Vector3.Lerp(slope, to * length, distance / Mathf.Max(.001f, length * .5f));
                velocity.Normalize();
                wanted = velocity * (Mathf.Max(driverMin, 1f - Mathf.Abs(Vector3.Dot(Ride.Pose.right, velocity))) * maxSpeed);
                return true;
            }

            private (Vector3, Vector3) Ahead(Actor from)
            {
                var next = After(from);
                if (next == null) return (Where(from), Where(from));
                var later = After(next);
                return (Where(next), Where(later ?? next));
            }

            // true means end of the road.
            private bool Reached()
            {
                beforePrevious = previous;
                previous = Middle;
                var passed = corner;
                Map.Fire(passed, "OnPass", Pose.gameObject);
                float speed = passed.Entity.Keys.Number("speed");
                if (speed is > 0f and <= 1f)
                {
                    driverMax = speed;
                    Recalculate();
                }
                if (corner != passed) return false; // OnPass sent us somewhere else already.
                corner = After(passed);
                if (corner == null)
                {
                    Forget();
                    return true;
                }
                (Vector3 post, Vector3 far) = Ahead(corner);
                bend = nextBend;
                nextBend = new Bend(previous, Where(corner), post, far);
                along = Mathf.Max(0f, along - 1f);
                Hop();
                return bend == null;
            }

            // CheckForTeleport. some paths just put the truck where it needs to be.
            private void Hop()
            {
                if (corner == null || corner.Entity.Kind != "path_track" || !corner.Entity.HasFlag(Teleports)) return;
                Vector3 at = Where(corner) + Vector3.up * (8f * SourceBsp.Units);
                var facing = corner.Object.transform.rotation;
                if (After(corner) is { } next)
                {
                    Vector3 way = Where(next) - Where(corner);
                    if (way.sqrMagnitude > 1e-6f) facing = Quaternion.LookRotation(way);
                }
                Ride.Body.position = at;
                Ride.Body.rotation = facing;
                Ride.Pose.SetPositionAndRotation(at, facing);
                Ride.Body.linearVelocity = Ride.Body.angularVelocity = Vector3.zero;
                Forget();
                Map.Fire(corner, "OnPass", Pose.gameObject);
                corner = After(corner);
            }

            private void Drive()
            {
                Vector3 velocity = Ride.Body.linearVelocity / SourceBsp.Units, want = wanted.normalized;
                float speed = velocity.magnitude, goal = wanted.magnitude;
                bool behind = Vector3.Dot(Ride.Pose.forward, want) < 0f, wrong = Vector3.Dot(velocity, want) < 0f;
                Ride.Braking = false;
                if (wrong || speed < goal) Ride.Throttle = behind ? -1f : 1f;
                else
                {
                    Ride.Throttle = 0f;
                    Ride.Braking = speed - 200f > goal;
                }
                Ride.Steering = Vector3.Dot(Ride.Pose.right, want) * (behind ? -1f : 1f) * (Apc.SteerDegrees / 90f);
            }

            internal override void Removed()
            {
                if (Ride != null && Ride.Driver == this) Ride.Driver = null;
            }
        }

        // hl2/npc_apcdriver.cpp
        internal sealed class ApcDriver : VehicleDriver
        {
            private const uint NoRockets = 0x10000, NoGun = 0x20000;
            private const float Remember = 4f;
            private bool disabled;
            private float seen = -Remember;
            internal override AiClass Class => AiClass.Combine;
            protected override bool GunAllowed => base.GunAllowed && !HasFlag(NoGun) && !disabled && !Carried;
            protected override bool RocketsAllowed => base.RocketsAllowed && !HasFlag(NoRockets) && !disabled && !Carried;
            private bool Carried => Mathf.Abs(Ride.Body.linearVelocity.y) >= 15f * SourceBsp.Units;

            internal override void Spawn()
            {
                base.Spawn();
                Armed();
                LookDistance = Apc.RocketFar * SourceBsp.Units;
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input is not ("enablefiring" or "disablefiring")) return base.Input(input, parameter, activator, caller);
                disabled = input == "disablefiring";
                return true;
            }

            protected override bool Sees(Transform target)
            {
                if (disabled || Carried) return false;
                bool visible = base.Sees(target);
                if (visible && target == Enemy) seen = Time.time;
                bool sticky = Map.IsLocalPlayer(target.gameObject) ||
                    target.GetComponentInParent<GNPC>() is { } npc && Map.npcActors.TryGetValue(npc, out var known) && IsBullseyeKind(known.Entity.Kind);
                return visible || sticky && Time.time - seen <= Remember;
            }
        }

        // physobj.cpp CPhysMagnet
        internal sealed class Magnet : Logic
        {
            private const uint Frozen = 2, Suck = 4, Loose = 8, CoastHack = 16;
            private readonly List<(Actor Held, Rigidbody Body, Joint Joint)> held = new();
            private float nextSuck;
            internal bool On { get; private set; } = true;
            internal bool HitSomething;
            internal Rigidbody Body { get; private set; }
            internal Transform Hook { get; private set; }
            internal float Load => held.Sum(item => item.Body ? item.Body.mass : 0f);
            internal int Count => held.Count;

            internal override void Spawn()
            {
                foreach (var part in Pose.GetComponentsInChildren<MeshCollider>()) part.convex = true;
                Body = Pose.GetComponent<Rigidbody>();
                if (!Body) Body = Pose.gameObject.AddComponent<Rigidbody>();
                // HL2: massscale 1000 makes this heavier than a house, which physx joints hate. it stops at ten tons.
                float mass = Map.WaterPhysics?.Surfaces.Model(Keys.Get("model")).Mass ?? 0f, scale = Number("massscale");
                Body.mass = Mathf.Clamp((mass > 0f ? mass : 50f) * (scale > 0f ? scale : 1f), 1f, 10000f);
                Body.isKinematic = HasFlag(Frozen);
                Body.linearDamping = .2f;
                Body.angularDamping = .5f;
                Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                Pose.gameObject.AddComponent<HitRelay>().Hit = Bump;
            }

            internal override void Activate()
            {
                var rig = Map.visualGeometry?.Rig(Actor.Object, Keys.Get("model"), (int)Number("skin"));
                Hook = rig && rig.Attachment("magnetcable_a") is { } ring ? ring : Pose;
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "turnon": Switch(true); return true;
                    case "turnoff": Switch(false); return true;
                    case "toggle": Switch(!On); return true;
                    default: return false;
                }
            }

            internal void Switch(bool on)
            {
                On = on;
                if (on) return;
                foreach (var item in held) if (item.Joint) Destroy(item.Joint);
                held.Clear();
            }

            private void Bump(Collision contact)
            {
                HitSomething = true;
                var other = contact.rigidbody;
                var actor = Map.ActorOf(other ? other.gameObject : contact.collider.gameObject);
                Pull(other);
                if (!On || Number("maxobjects") is > 0f and var most && held.Count >= most) return;
                if (HasFlag(CoastHack) && actor?.Entity.Kind != "prop_vehicle_jeep")
                {
                    if (actor == null) return;
                    if (Map.CanHurt(contact.collider)) Map.HurtMapActor(contact.collider, 1e5f, Actor.Object);
                    else if (other && !other.isKinematic) Map.RemoveActor(actor, Actor.Object);
                    return;
                }
                if (actor == null || !other || other.isKinematic || !Metal(actor) || held.Any(item => item.Body == other)) return;
                Vector3 at = contact.contactCount > 0 ? contact.GetContact(0).point : other.worldCenterOfMass;
                // no joints from inside a contact callback.
                Map.Chore(() =>
                {
                    if (!Alive || !On || !other || held.Any(item => item.Body == other)) return false;
                    Joint joint;
                    if (!HasFlag(Loose)) joint = Pose.gameObject.AddComponent<FixedJoint>();
                    else
                    {
                        var ball = Pose.gameObject.AddComponent<ConfigurableJoint>();
                        ball.anchor = Pose.InverseTransformPoint(at);
                        ball.xMotion = ball.yMotion = ball.zMotion = ConfigurableJointMotion.Locked;
                        joint = ball;
                    }
                    joint.connectedBody = other;
                    joint.breakForce = Limit("forcelimit");
                    joint.breakTorque = Limit("torquelimit");
                    held.Add((actor, other, joint));
                    Fire("OnMagnetAttach");
                    return false;
                });
            }

            private float Limit(string key) => Number(key) > 0f ? Number(key) * .4536f * -Physics.gravity.y : float.PositiveInfinity;

            private bool Metal(Actor actor) => actor.Entity.Kind.StartsWith("prop_vehicle", StringComparison.Ordinal) ||
                Map.WaterPhysics == null || Map.WaterPhysics.Surfaces.Model(actor.Entity.Keys.Get("model")).Surface?.StartsWith("metal", StringComparison.OrdinalIgnoreCase) == true;

            private void Pull(Rigidbody touched)
            {
                if (!HasFlag(Suck) || !On || Time.time < nextSuck) return;
                nextSuck = Time.time + 2f;
                float u = SourceBsp.Units;
                Vector3 center = Pose.TransformPoint(Vector3.down * (96f * u)), pull = Pose.TransformPoint(Vector3.down * (64f * u));
                var seen = new HashSet<Rigidbody>();
                foreach (var part in Physics.OverlapSphere(center, 80f * u, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    var other = part.attachedRigidbody;
                    if (!other || other == touched || other == Body || other.isKinematic || other.mass >= 5000f || !seen.Add(other)) continue;
                    if (Map.MapTrace(Pose.position, other.position, out var hit, Pose) && hit.rigidbody != other) continue;
                    other.linearVelocity += (pull - other.position).normalized * (Mathf.Min(5f * other.mass, 2000f) * u);
                }
            }

            internal override void FixedTick()
            {
                for (int i = held.Count - 1; i >= 0; i--)
                {
                    if (held[i].Joint && held[i].Body) continue;
                    if (held[i].Joint) Destroy(held[i].Joint);
                    held.RemoveAt(i);
                    Fire("OnMagnetDetach");
                }
            }

            internal override void Removed() => Switch(false);
        }

        // hl2/vehicle_crane.cpp
        internal sealed class Crane : Logic
        {
            internal const float ExtensionMax = .01f * 1.5f, TurnMax = 1.2f * 1.5f;
            private const float SlowRaise = 5f;
            private SourceRig rig;
            private Magnet magnet;
            private Rigidbody tip, body;
            private SpringJoint cable;
            private LineRenderer rope;
            private AudioSource engine;
            private float extension, extensionRate, turn, nextDrop, raised = -100f, nextCreak;
            private bool wasExtending;
            private Vector3 lastTip;
            private const float PlayerExtension = .02f, PlayerTurn = 2.4f;
            private readonly SourceCameraRig view = new();
            private bool locked, triggerHeld, leaveHeld;
            private GameObject operating;
            internal bool Manned => operating;
            internal Mob Driver;
            internal int Push, Spin;
            internal float Wanted;
            internal bool Dropping { get; private set; }
            internal float Turning => turn;
            internal float ExtensionRate => extensionRate;
            internal Magnet Magnet => magnet;
            internal Vector3 Tip => tip ? tip.position : Pose.position;

            internal override void Spawn() => locked = Number("vehiclelocked") != 0f;

            internal override void Activate()
            {
                magnet = Map.FindTarget(Keys.Get("magnetname"))?.Logic as Magnet;
                if (magnet == null)
                {
                    Log.Warn($"[Source] crane {Keys.Get("targetname")} has no magnet called '{Keys.Get("magnetname")}'.");
                    Map.RemoveActor(Actor, null);
                    return;
                }
                if (!magnet.Activated)
                {
                    magnet.Activated = true;
                    magnet.Activate();
                }
                rig = Map.visualGeometry?.Rig(Actor.Object, Keys.Get("model"), (int)Number("skin"));
                foreach (var part in Pose.GetComponentsInChildren<Collider>()) Map.usable[part] = Actor;
                body = Pose.GetComponent<Rigidbody>();
                if (!body) body = Pose.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                tip = new GameObject("crane tip").AddComponent<Rigidbody>();
                tip.transform.SetParent(Map.transform, false);
                tip.isKinematic = true;
                tip.transform.position = End();
                cable = magnet.Pose.gameObject.AddComponent<SpringJoint>();
                cable.autoConfigureConnectedAnchor = false;
                cable.connectedBody = tip;
                cable.connectedAnchor = Vector3.zero;
                cable.anchor = magnet.Pose.InverseTransformPoint(magnet.Hook.position);
                cable.minDistance = 0f;
                cable.maxDistance = Vector3.Distance(tip.transform.position, magnet.Hook.position);
                cable.enableCollision = false;
                rope = tip.gameObject.AddComponent<LineRenderer>();
                rope.positionCount = 2;
                rope.widthMultiplier = 3f * SourceBsp.Units;
                rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rope.sharedMaterial = Map.visualGeometry?.BeamVisual("cable/cable");
                foreach (var mine in Pose.GetComponentsInChildren<Collider>())
                    foreach (var its in magnet.Pose.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(mine, its);
                magnet.Switch(false);
                Cable(1f);
            }

            private Vector3 End()
            {
                if (rig && rig.Attachment("cable_tip") is { } end)
                {
                    rig.Pose();
                    return end.position;
                }
                return Pose.position + Pose.forward * (Mathf.Lerp(700f, 1400f, extension * .5f) * SourceBsp.Units) + Vector3.up * (700f * SourceBsp.Units);
            }

            // the numbers over there are for ivp. same shape here, scaled by what actually hangs on it.
            private void Cable(float share)
            {
                float mass = magnet.Body.mass + magnet.Load;
                cable.spring = mass * 400f * share;
                cable.damper = share > 0f ? mass * 400f * Mathf.Max(.1f, share) : mass * 2f;
                if (share <= 0f) cable.spring = mass * 400f * (30f / 2e5f);
                magnet.Body.WakeUp();
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "lock": locked = true; return true;
                    case "unlock": locked = false; return true;
                    case "forceplayerin": ClimbIn(); return true;
                    case "use":
                        if (activator && Map.IsLocalPlayer(activator)) ClimbIn();
                        return true;
                    default: return false;
                }
            }

            private void ClimbIn()
            {
                if (operating || locked || Driver != null || cable == null || !Map.Player) return;
                Map.EmptySeats(this);
                if (!view.Mount(SeatOf(rig, Pose))) return;
                operating = Map.Player;
                triggerHeld = leaveHeld = true;
                Fire("PlayerOn", operating);
            }

            private void ClimbOut()
            {
                if (!operating) return;
                var who = operating;
                operating = null;
                Push = Spin = 0;
                if (rig) rig.Pose();
                var step = rig ? rig.Attachment("vehicle_driver_exit") : null;
                // that one's at the feet, everybody else's is at the eyes.
                view.Leave(step ? new Pose(step.position + Vector3.up * (64f * SourceBsp.Units), Quaternion.identity) : SeatOf(rig, Pose));
                Fire("PlayerOff", who);
            }

            internal override bool Seated => operating;
            internal override void Eject() => ClimbOut();

            private void Operate()
            {
                bool leave = SourceGameHooks.LeaveHeld, trigger = SourceGameHooks.AttackHeld || SourceGameHooks.Attack2Held;
                if (leave && !leaveHeld && !locked && turn == 0f)
                {
                    leaveHeld = true;
                    ClimbOut();
                    return;
                }
                leaveHeld = leave;
                var stick = SourceGameHooks.DriveStick;
                Spin = stick.x < -.3f ? 1 : stick.x > .3f ? -1 : 0;
                Push = stick.y > .3f ? 1 : stick.y < -.3f ? -1 : 0;
                if (trigger && !triggerHeld) DropMagnet();
                triggerHeld = trigger;
            }

            internal void DropMagnet()
            {
                if (magnet.Load > 0f) { SwitchMagnet(false); return; }
                if (Dropping || Time.time < nextDrop) return;
                SwitchMagnet(true);
                Dropping = true;
                magnet.HitSomething = false;
                Cable(0f);
                Map.MapSound("Crane_magnet_release", Tip, Pose.gameObject);
            }

            internal void SwitchMagnet(bool on)
            {
                if (magnet.On == on) return;
                magnet.Switch(on);
                Map.MapSound("Crane_magnet_toggle", magnet.Pose.position, magnet.Pose.gameObject);
            }

            internal override void FixedTick()
            {
                if (cable == null || !magnet.Alive) return;
                float dt = Time.fixedDeltaTime;
                if (operating) Operate();
                if (operating || Driver == null)
                {
                    // gordon gets gentler gears than the npcs do.
                    bool back = Spin != 0 && turn * Spin < 0f;
                    turn = Mathf.MoveTowards(turn, Spin * PlayerTurn, (Spin == 0 || back ? 1f : .4f) * dt);
                    extensionRate = Mathf.MoveTowards(extensionRate, Push * PlayerExtension, (Push == 0 ? .04f : .012f) * dt);
                }
                else turn = Spin == 0 ? Mathf.MoveTowards(turn, 0f, 5f * dt) : Spin * Wanted;
                if (!operating && Driver != null) extensionRate = Driver == null || Push == 0 ? Mathf.MoveTowards(extensionRate, 0f, .4f * dt)
                    : Mathf.MoveTowards(extensionRate, Push * ExtensionMax, .012f * dt);
                if (turn != 0f)
                {
                    var facing = Pose.rotation * Quaternion.Euler(0f, -turn * 10f * dt, 0f);
                    Pose.rotation = facing;
                    body.rotation = facing;
                }
                if (extensionRate != 0f)
                {
                    extension = Mathf.Clamp(extension + extensionRate * 10f * dt, 0f, 2f);
                    if (rig) rig.SetPose("armextensionpose", extension);
                }
                if (turn != 0f || extensionRate != 0f) tip.MovePosition(End());
                // the spring's plain damping works in every direction over there, that's what stops it swinging like a church bell.
                // HL2: 2e5 over fifty tons of magnet is about 4 a second. sideways only here so it still drops at full speed.
                Vector3 drift = magnet.Body.linearVelocity - (lastTip == Vector3.zero ? Vector3.zero : (tip.position - lastTip) / dt);
                lastTip = tip.position;
                drift.y = 0f;
                if (!magnet.HitSomething || !Dropping) magnet.Body.AddForce(drift * -4f, ForceMode.Acceleration);
                if (Dropping)
                {
                    if (magnet.HitSomething)
                    {
                        Dropping = false;
                        nextDrop = Time.time + 3f;
                        raised = Time.time;
                        Map.MapSound("Crane_magnet_reelin", magnet.Pose.position, magnet.Pose.gameObject);
                    }
                }
                else if (Time.time < raised + SlowRaise + .1f) Cable(Mathf.Lerp(.05f, 1f, (Time.time - raised) / SlowRaise));
                if (magnet.Load <= 100f || Time.time < nextCreak) return;
                if (Random.value <= .95f - .1f * Mathf.Clamp01(Mathf.Abs(turn) / TurnMax)) return;
                nextCreak = Time.time + 5f;
                Map.MapSound("Crane_magnet_creak", magnet.Pose.position, magnet.Pose.gameObject);
            }

            internal override void Tick()
            {
                if (cable == null || !magnet.Alive) return;
                if (operating && !Map.ViewControlActive) view.Follow(SeatOf(rig, Pose));
                rope.SetPosition(0, tip.transform.position);
                rope.SetPosition(1, magnet.Hook.position);
                bool turning = Mathf.Abs(turn) > .01f, extending = Push != 0;
                if (turning && !engine) engine = Map.LoopSound("Crane_firstgear", Pose);
                else if (!turning && engine)
                {
                    Destroy(engine.gameObject);
                    Map.MapSound("Crane_throttleoff_slowspeed", Pose.position, Pose.gameObject);
                }
                if (extending != wasExtending) Map.MapSound(extending ? "Crane_extend_start" : "Crane_extend_stop", Pose.position, Pose.gameObject);
                wasExtending = extending;
            }

            internal override void Removed()
            {
                view.Dismount();
                operating = null;
                if (cable) Destroy(cable);
                if (tip) Destroy(tip.gameObject);
                if (engine) Destroy(engine.gameObject);
            }
        }

        // hl2/npc_cranedriver.cpp
        internal sealed class CraneDriver : Mob
        {
            private const uint Inactive = 1 << 16;
            private const float Near = 700f, Far = 1400f;
            private enum Job { Idle, Reach, Drop, Carry, Pause, Rest }
            private readonly HashSet<Actor> done = new();
            private Crane crane;
            private Actor pickup;
            private Job job;
            private Vector3 goal;
            private float offBy = 999f, wait, nextThink;
            private bool active, forcedPickup, forcedDrop;
            internal override bool TakesHits => false;
            internal string Doing => job.ToString();

            internal override void Spawn()
            {
                active = !HasFlag(Inactive);
                ViewCone = -1f;
            }

            internal override void Activate()
            {
                crane = Map.FindTarget(Keys.Get("vehicle"))?.Logic as Crane;
                if (crane == null)
                {
                    Log.Warn($"[Source] npc_cranedriver {Keys.Get("targetname")} can't find crane '{Keys.Get("vehicle")}'.");
                    Map.RemoveActor(Actor, null);
                    return;
                }
                crane.Driver = this;
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input is not ("forcepickup" or "forcedrop")) return base.Input(input, parameter, activator, caller);
                var target = Map.FindTarget(parameter, activator, caller);
                if (target == null)
                {
                    Log.Warn($"[Source] crane driver can't find '{parameter}'.");
                    return true;
                }
                active = true;
                forcedPickup = input == "forcepickup";
                forcedDrop = !forcedPickup;
                offBy = 999f;
                if (forcedPickup)
                {
                    crane.SwitchMagnet(false);
                    pickup = target;
                    Movable(target);
                    job = Job.Reach;
                }
                else
                {
                    pickup = null;
                    goal = BodyObject(target).transform.position;
                    job = Job.Carry;
                }
                return true;
            }

            // jeeps are scenery until somebody lifts one.
            private void Movable(Actor target)
            {
                if (BodyOf(target) || !target.Entity.Kind.StartsWith("prop_vehicle", StringComparison.Ordinal)) return;
                foreach (var part in target.Object.GetComponentsInChildren<MeshCollider>()) part.convex = true;
                var body = target.Object.AddComponent<Rigidbody>();
                float mass = Map.WaterPhysics?.Surfaces.Model(target.Entity.Keys.Get("model")).Mass ?? 0f;
                body.mass = mass > 1f ? mass : 800f;
                Map.RegisterPhysicsObject?.Invoke(body);
            }

            internal override void Tick()
            {
                if (!crane.Alive || crane.Magnet == null)
                {
                    Map.RemoveActor(Actor, null);
                    return;
                }
                if (Time.time < nextThink) return;
                nextThink = Time.time + .1f;
                Pose.position = crane.Pose.position;
                if (!active) return;
                CheckEnemy();
                Look();
                Decide();
                Drive();
            }

            private bool InReach(Vector3 at)
            {
                Vector3 flat = at - crane.Pose.position;
                flat.y = 0f;
                return flat.magnitude / SourceBsp.Units is >= Near and <= Far;
            }

            private void Decide()
            {
                bool loaded = crane.Magnet.Load > 0f;
                if (pickup != null && loaded)
                {
                    if (forcedPickup) Fire("OnPickedUpObject", BodyObject(pickup));
                    done.Add(pickup);
                    pickup = null;
                    job = Job.Idle;
                }
                if (pickup is { Removed: true }) pickup = null;
                switch (job)
                {
                    case Job.Idle:
                        if (pickup != null) Start(Job.Reach);
                        else if (!forcedPickup && !forcedDrop && Enemy)
                        {
                            if (loaded && InReach(Enemy.position)) Start(Job.Carry);
                            else if (!loaded) Find();
                        }
                        break;
                    case Job.Reach:
                        if (pickup == null) job = Job.Idle;
                        else if (Steady())
                        {
                            crane.DropMagnet();
                            wait = Time.time + .5f;
                            job = Job.Drop;
                        }
                        break;
                    case Job.Drop:
                        if (Time.time > wait && !crane.Dropping) job = Job.Idle;
                        break;
                    case Job.Carry:
                        if (!Steady()) break;
                        float pause = Number("releasepause");
                        if (loaded && forcedDrop && pause > 0f)
                        {
                            wait = Time.time + pause;
                            Fire("OnPausingBeforeDrop", Actor.Object);
                            job = Job.Pause;
                            break;
                        }
                        Release(loaded);
                        break;
                    case Job.Pause:
                        if (Time.time > wait) Release(true);
                        break;
                    case Job.Rest:
                        if (Time.time > wait) job = Job.Idle;
                        break;
                }
            }

            private void Start(Job next)
            {
                offBy = 999f;
                job = next;
            }

            private void Release(bool loaded)
            {
                if (loaded && forcedDrop) Fire("OnDroppedObject", Actor.Object);
                crane.SwitchMagnet(false);
                forcedDrop = false;
                wait = Time.time + 2f;
                job = Job.Rest;
            }

            private bool Steady()
            {
                bool careful = forcedPickup || forcedDrop;
                return offBy < (careful ? 30f : 90f) && Mathf.Abs(crane.Turning) < .1f &&
                    crane.Magnet.Body.linearVelocity.magnitude / SourceBsp.Units < (careful ? 10f : 100f);
            }

            private void Find()
            {
                float heaviest = 0f;
                foreach (var actor in Map.actors)
                {
                    if (actor.Removed || !actor.Object || actor == crane.Actor || actor == crane.Magnet.Actor || done.Contains(actor)) continue;
                    var body = actor.Object.GetComponent<Rigidbody>();
                    if (!body || body.isKinematic || body.mass <= heaviest || body.mass is >= 10000f or <= 500f || !InReach(body.position)) continue;
                    heaviest = body.mass;
                    pickup = actor;
                }
                if (pickup == null) done.Clear();
            }

            private void Drive()
            {
                Vector3 target = goal;
                if (pickup != null) target = CenterOf(pickup);
                else if (!forcedPickup && !forcedDrop && Enemy) target = Enemy.position;
                else if (job is Job.Idle or Job.Rest)
                {
                    crane.Push = crane.Spin = 0;
                    return;
                }
                Vector3 base_ = crane.Pose.position, tip = crane.Tip;
                Vector2 to = new(target.x - base_.x, target.z - base_.z), now = new(tip.x - base_.x, tip.z - base_.z);
                float u = SourceBsp.Units;
                offBy = (to - now).magnitude / u;
                float slack = 50f + 50f * Mathf.Abs(crane.ExtensionRate / .01f), gap = to.sqrMagnitude - now.sqrMagnitude;
                if (forcedPickup || forcedDrop) slack = 15f;
                // HL2: they compare squared lengths with a squared slack. only the sign and a dead zone survive that, so this uses real distances.
                float reach = (to.magnitude - now.magnitude) / u;
                crane.Push = Mathf.Abs(reach) <= slack * .5f ? 0 : gap > 0f ? 1 : -1;
                Vector3 aim = new(to.x, 0f, to.y), boom = new(now.x, 0f, now.y);
                float angle = Vector3.SignedAngle(boom, aim, Vector3.up), rate = Mathf.Min(Crane.TurnMax, Crane.TurnMax * Mathf.Abs(angle) / 15f);
                // one brain tick must not swing past the target.
                rate = Mathf.Min(rate, Mathf.Abs(angle) / (10f * .1f));
                crane.Wanted = rate;
                crane.Spin = rate < .05f ? 0 : angle > 0f ? -1 : 1;
            }

            internal override void Removed()
            {
                if (crane != null && crane.Driver == this) crane.Driver = null;
            }
        }
    }
}
