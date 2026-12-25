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
    internal sealed partial class SourceEntityIO
    {
        internal sealed class SmokeFx
        {
            internal string Kind = "";
            internal bool Emit;
            internal Color Color1 = Color.white, Color2 = Color.white;
            internal float StartSize = 25f, EndSize = 80f, Speed = 120f, Spread = 15f, JetLength = 80f, Rate = 26f;
            internal float Roll = 8f, BaseSpread, Twist, WindAngle, WindSpeed, Alpha = 1f;
            internal float DrawWidth = 32f, Spacing = 64f, Density = 1f, Ramp, RotationSpeed, MovementSpeed = 20f;
            internal float SizeMin = 1f, SizeMax = 3f, SpeedMax = 8f, LifetimeMin = 1f, LifetimeMax = 2f, DistMax = 512f, FallSpeed;
            internal float Accum, NextBounds;
            internal int Emitted;
            internal Bounds Bounds;
            internal bool HasBounds;
        }

        internal sealed class GunfireFx
        {
            internal string Target = "", Sound = "";
            internal int MinBurst = 3, MaxBurst = 5, ShotsRemaining, ShotsFired, Bursts;
            internal float MinDelay = 1f, MaxDelay = 3f, Rate = 10f, Spread, Bias = 1f, NextBurst = -1f, NextShot;
            internal bool Active, Collide;
        }

        private readonly List<Actor> smokeActors = new();
        private readonly List<Actor> gunfireActors = new();

        // server/smokestack.cpp:50-150 CSmokeStack keys and inputs.
        private void BindSmokeStack(Actor actor)
        {
            var keys = actor.Entity.Keys;
            keys.TryGetVector("rendercolor", out var rgb);
            actor.Smoke = new SmokeFx
            {
                Kind = "smokestack",
                Emit = keys.Number("InitialState") != 0f,
                StartSize = keys.Number("StartSize", 25f),
                EndSize = keys.Number("EndSize", 80f),
                BaseSpread = keys.Number("BaseSpread"),
                Twist = keys.Number("Twist"),
                Roll = keys.Number("Roll"),
                WindAngle = keys.Number("WindAngle"),
                WindSpeed = keys.Number("WindSpeed"),
                JetLength = keys.Number("JetLength", 80f),
                Spread = keys.Number("SpreadSpeed", 15f),
                Speed = keys.Number("Speed", 120f),
                Rate = keys.Number("Rate", 26f),
                Color1 = new Color(rgb.x / 255f, rgb.y / 255f, rgb.z / 255f, 1f),
                Color2 = new Color(rgb.x / 255f, rgb.y / 255f, rgb.z / 255f, 1f),
                Alpha = Mathf.Clamp01(keys.Number("renderamt", 255f) / 255f)
            };
            smokeActors.Add(actor);
        }

        // server/func_smokevolume.cpp:40-105: Color1 to Color2 puffs in a brush box, Density and movement inputs.
        private void BindSmokeVolume(Actor actor)
        {
            var keys = actor.Entity.Keys;
            keys.TryGetVector("Color1", out var c1);
            keys.TryGetVector("Color2", out var c2);
            actor.Smoke = new SmokeFx
            {
                Kind = "smokevolume",
                Emit = true,
                Color1 = new Color(c1.x / 255f, c1.y / 255f, c1.z / 255f, 1f),
                Color2 = new Color(c2.x / 255f, c2.y / 255f, c2.z / 255f, 1f),
                DrawWidth = keys.Number("ParticleDrawWidth", 32f),
                Spacing = Mathf.Max(1f, keys.Number("ParticleSpacingDistance", 64f)),
                Density = keys.Number("Density", 1f),
                Ramp = keys.Number("DensityRampSpeed"),
                RotationSpeed = keys.Number("RotationSpeed"),
                MovementSpeed = keys.Number("MovementSpeed", 20f)
            };
            smokeActors.Add(actor);
        }

        // server/func_dust.cpp:102-215: dust motes and clouds in a brush volume.
        private void BindDust(Actor actor)
        {
            var keys = actor.Entity.Keys;
            keys.TryGetVector("Color", out var rgb);
            actor.Smoke = new SmokeFx
            {
                Kind = "dust",
                Emit = true,
                Rate = keys.Number("SpawnRate", 20f),
                SizeMin = keys.Number("SizeMin", 1f),
                SizeMax = keys.Number("SizeMax", 2f),
                SpeedMax = keys.Number("SpeedMax", 8f),
                LifetimeMin = keys.Number("LifetimeMin", 1f),
                LifetimeMax = keys.Number("LifetimeMax", 2f),
                DistMax = keys.Number("DistMax", 512f),
                FallSpeed = keys.Number("FallSpeed"),
                Color1 = new Color(rgb.x / 255f, rgb.y / 255f, rgb.z / 255f, 1f),
                Color2 = Color.white,
                Alpha = 1f
            };
            smokeActors.Add(actor);
        }

        // server/func_dust.cpp:296-332: env_dustpuff spawns one dust burst along its angles.
        private void BindDustPuff(Actor actor)
        {
            actor.Smoke = new SmokeFx { Kind = "dustpuff", Rate = actor.Entity.Keys.Number("scale", 1f) };
            smokeActors.Add(actor);
        }

        // server/effects.cpp:1978-2094 CEnvGunfire keys.
        private void BindGunfire(Actor actor)
        {
            var keys = actor.Entity.Keys;
            var gun = new GunfireFx
            {
                Target = keys.Get("target"),
                Sound = keys.Get("shootsound"),
                MinBurst = Mathf.Max(1, (int)keys.Number("minburstsize", 3f)),
                MaxBurst = Mathf.Max(1, (int)keys.Number("maxburstsize", 5f)),
                MinDelay = keys.Number("minburstdelay", 1f),
                MaxDelay = keys.Number("maxburstdelay", 3f),
                Rate = Mathf.Max(.1f, keys.Number("rateoffire", 10f)),
                Spread = keys.Number("spread"),
                Bias = keys.Number("bias", 1f),
                Collide = keys.Number("collisions") != 0f,
                Active = keys.Number("startdisabled") == 0f
            };
            if (gun.MaxBurst < gun.MinBurst) gun.MinBurst = gun.MaxBurst;
            if (gun.MaxDelay < gun.MinDelay) gun.MinDelay = gun.MaxDelay;
            if (gun.Active) gun.NextBurst = Time.time;
            actor.Gunfire = gun;
            gunfireActors.Add(actor);
        }

        private bool SmokeInput(Actor actor, string input, string parameter)
        {
            var smoke = actor.Smoke;
            if (smoke == null) return false;
            switch (smoke.Kind)
            {
                case "smokestack":
                    switch (input)
                    {
                        case "turnon": smoke.Emit = true; return true;
                        case "turnoff": smoke.Emit = false; return true;
                        case "toggle": smoke.Emit = !smoke.Emit; return true;
                        case "jetlength": if (TryNumber(parameter, out float length)) smoke.JetLength = length; return true;
                        case "spreadspeed": if (TryNumber(parameter, out float spread)) smoke.Spread = spread; return true;
                        case "speed": if (TryNumber(parameter, out float speed)) smoke.Speed = speed; return true;
                        case "rate": if (TryNumber(parameter, out float rate)) smoke.Rate = rate; return true;
                        default: return false;
                    }
                case "smokevolume":
                    switch (input)
                    {
                        case "setrotationspeed": if (TryNumber(parameter, out float rotation)) smoke.RotationSpeed = rotation; return true;
                        case "setmovementspeed": if (TryNumber(parameter, out float movement)) smoke.MovementSpeed = movement; return true;
                        case "setdensity": if (TryNumber(parameter, out float density)) smoke.Density = density; return true;
                        default: return false;
                    }
                case "dust":
                    switch (input)
                    {
                        case "turnon": smoke.Emit = true; return true;
                        case "turnoff": smoke.Emit = false; return true;
                        default: return false;
                    }
                case "dustpuff":
                    if (input != "spawndust") return false;
                    actor.Value++;
                    SpawnDustPuff(actor);
                    return true;
                default:
                    return false;
            }
        }

        private bool GunfireInput(Actor actor, string input)
        {
            var gun = actor.Gunfire;
            if (gun == null) return false;
            switch (input)
            {
                case "enable":
                    gun.Active = true;
                    gun.NextBurst = Time.time;
                    actor.Enabled = true;
                    return true;
                case "disable":
                    gun.Active = false;
                    gun.ShotsRemaining = 0;
                    actor.Enabled = false;
                    return true;
                default:
                    return false;
            }
        }

        // server/func_dust.cpp:367-400: dust puffs use the entity angles and scale.
        private void SpawnDustPuff(Actor actor)
        {
            var fx = HL2FXLibrary.Ready ? HL2FXLibrary.Instance : null;
            if (fx == null) return;
            float scale = Mathf.Max(.1f, actor.Smoke?.Rate ?? 1f);
            fx.Dust(actor.Object.transform.position, actor.Object.transform.forward, scale * 8f, 120f);
        }

        private bool CacheBounds(Actor actor, out Bounds bounds)
        {
            bounds = default;
            if (!actor.Object) return false;
            var renderer = actor.Object.GetComponentInChildren<Renderer>();
            if (renderer)
            {
                bounds = renderer.bounds;
                return true;
            }
            var collider = actor.Object.GetComponentInChildren<Collider>();
            if (collider)
            {
                bounds = collider.bounds;
                return true;
            }
            return false;
        }

        private void UpdateSmoke()
        {
            float dt = Time.deltaTime;
            float now = Time.time;
            var fx = HL2FXLibrary.Ready ? HL2FXLibrary.Instance : null;
            foreach (var actor in smokeActors)
            {
                var smoke = actor.Smoke;
                if (smoke == null || actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                if (!smoke.Emit || dt <= 0f) continue;
                switch (smoke.Kind)
                {
                    case "smokestack":
                        if (smoke.Rate <= 0f || smoke.Speed <= 0f) break;
                        smoke.Accum += smoke.Rate * dt;
                        int stackEmit = 0;
                        while (smoke.Accum >= 1f && stackEmit < 16) { smoke.Accum -= 1f; stackEmit++; }
                        smoke.Emitted += stackEmit;
                        if (fx != null && stackEmit > 0)
                        {
                            // server/smokestack.cpp:120-160: wind pushes the plume sideways, BaseSpread widens the base.
                            Vector3 forward = actor.Object.transform.forward;
                            Vector3 drift = Quaternion.Euler(0f, smoke.WindAngle, 0f) * Vector3.forward * (smoke.WindSpeed * SourceBsp.Units);
                            float life = Mathf.Max(.05f, smoke.JetLength / Mathf.Max(1f, smoke.Speed));
                            for (int i = 0; i < stackEmit; i++)
                            {
                                Vector3 origin = actor.Object.transform.position +
                                    Random.insideUnitSphere * (smoke.BaseSpread * SourceBsp.Units);
                                Vector3 dir = (forward + drift + actor.Object.transform.right * (smoke.Twist * .01f)).normalized;
                                fx.Steam(origin, dir, smoke.Speed * SourceBsp.Units, smoke.Spread * SourceBsp.Units,
                                    smoke.StartSize, smoke.EndSize, life, smoke.Roll, smoke.Color1, smoke.Alpha);
                            }
                        }
                        break;
                    case "smokevolume":
                        if (smoke.Density <= 0f) break;
                        if (!smoke.HasBounds && now >= smoke.NextBounds && CacheBounds(actor, out smoke.Bounds))
                        {
                            smoke.HasBounds = true;
                            smoke.NextBounds = now + 1f;
                        }
                        if (!smoke.HasBounds) break;
                        float volume = Mathf.Max(1f, smoke.Bounds.size.x * smoke.Bounds.size.y * smoke.Bounds.size.z);
                        float spacing = smoke.Spacing * SourceBsp.Units;
                        float target = Mathf.Clamp(smoke.Density * volume / Mathf.Max(.001f, spacing * spacing * spacing), 1f, 40f);
                        smoke.Accum += target * dt;
                        int volumeEmit = 0;
                        while (smoke.Accum >= 1f && volumeEmit < 12) { smoke.Accum -= 1f; volumeEmit++; }
                        smoke.Emitted += volumeEmit;
                        if (fx != null)
                        {
                            for (int i = 0; i < volumeEmit; i++)
                            {
                                Vector3 point = new Vector3(
                                    Random.Range(smoke.Bounds.min.x, smoke.Bounds.max.x),
                                    Random.Range(smoke.Bounds.min.y, smoke.Bounds.max.y),
                                    Random.Range(smoke.Bounds.min.z, smoke.Bounds.max.z));
                                Color color = Color.Lerp(smoke.Color1, smoke.Color2, Random.value);
                                fx.Steam(point, Random.onUnitSphere, smoke.MovementSpeed * SourceBsp.Units, 0f,
                                    smoke.DrawWidth, smoke.DrawWidth * 1.5f, Mathf.Max(.5f, 3f / Mathf.Max(.1f, smoke.Density)),
                                    smoke.RotationSpeed * .25f, color, Mathf.Clamp01(smoke.Density) * .5f);
                            }
                        }
                        break;
                    case "dust":
                        if (smoke.Rate <= 0f) break;
                        if (!smoke.HasBounds && now >= smoke.NextBounds && CacheBounds(actor, out smoke.Bounds))
                        {
                            smoke.HasBounds = true;
                            smoke.NextBounds = now + 1f;
                        }
                        if (!smoke.HasBounds) break;
                        smoke.Accum += smoke.Rate * dt;
                        int dustEmit = 0;
                        while (smoke.Accum >= 1f && dustEmit < 8) { smoke.Accum -= 1f; dustEmit++; }
                        smoke.Emitted += dustEmit;
                        if (fx != null)
                        {
                            for (int i = 0; i < dustEmit; i++)
                            {
                                Vector3 point = new Vector3(
                                    Random.Range(smoke.Bounds.min.x, smoke.Bounds.max.x),
                                    Random.Range(smoke.Bounds.min.y, smoke.Bounds.max.y),
                                    Random.Range(smoke.Bounds.min.z, smoke.Bounds.max.z));
                                fx.Steam(point, Vector3.down, smoke.FallSpeed * SourceBsp.Units, smoke.SpeedMax * SourceBsp.Units,
                                    Random.Range(smoke.SizeMin, smoke.SizeMax), Random.Range(smoke.SizeMin, smoke.SizeMax) * 1.5f,
                                    Random.Range(smoke.LifetimeMin, smoke.LifetimeMax), 1f, smoke.Color1, .4f);
                            }
                        }
                        break;
                }
            }
        }

        // server/effects.cpp:1995-2094 CEnvGunfire::ShootThink / BurstThink
        internal void UpdateGunfire()
        {
            float now = Time.time;
            foreach (var actor in gunfireActors)
            {
                var gun = actor.Gunfire;
                if (gun == null || actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                if (actor.Enabled != gun.Active) actor.Enabled = gun.Active;
                if (!gun.Active) continue;
                // effects.cpp:2188-2191: ShootThink stops when there is no target.
                if (gun.Target.Length == 0 || Find(gun.Target) == null)
                {
                    gun.Active = false;
                    gun.ShotsRemaining = 0;
                    gun.NextBurst = -1f;
                    actor.Enabled = false;
                    continue;
                }
                if (gun.ShotsRemaining <= 0)
                {
                    if (gun.NextBurst < 0f) gun.NextBurst = now + Random.Range(gun.MinDelay, gun.MaxDelay);
                    if (now < gun.NextBurst) continue;
                    gun.ShotsRemaining = Random.Range(gun.MinBurst, gun.MaxBurst + 1);
                    gun.Bursts++;
                    gun.NextShot = now;
                }
                while (gun.ShotsRemaining > 0 && now >= gun.NextShot)
                {
                    gun.ShotsRemaining--;
                    gun.ShotsFired++;
                    gun.NextShot += 1f / gun.Rate;
                    GunfireShot(actor, gun);
                }
                if (gun.ShotsRemaining <= 0) gun.NextBurst = now + Random.Range(gun.MinDelay, gun.MaxDelay);
            }
        }

        private void GunfireShot(Actor actor, GunfireFx gun)
        {
            Vector3 muzzle = actor.Object.transform.position;
            var targetActor = Find(gun.Target);
            if (targetActor?.Object == null) return;
            Vector3 target = targetActor.Object.transform.position;
            Vector3 direction = target - muzzle;
            float distance = direction.magnitude;
            if (distance < 1e-4f) return;
            direction /= distance;
            // effects.cpp:2112-2128: spread codes 1, 5, 10 and 15 are fixed degree cones, anything else is a straight line.
            float degrees = gun.Spread switch { 1f => 1f, 5f => 5f, 10f => 10f, 15f => 15f, _ => 0f };
            if (degrees > 0f) direction = (direction + Random.insideUnitSphere * Mathf.Tan(degrees * Mathf.Deg2Rad)).normalized;
            target = muzzle + direction * distance;
            var fx = HL2FXLibrary.Ready ? HL2FXLibrary.Instance : null;
            if (fx != null)
            {
                fx.Smoke(muzzle, .35f, 1);
                fx.Sparks(target, 1, 6, (muzzle - target).normalized);
            }
            if (gun.Sound.Length > 0 && loadSound != null && actor.Object && !actor.Sound)
            {
                var clip = loadSound(gun.Sound);
                if (clip)
                {
                    actor.Sound = actor.Object.AddComponent<AudioSource>();
                    actor.Sound.clip = clip;
                    actor.Sound.spatialBlend = 1f;
                    actor.Sound.maxDistance = 60f;
                    actor.Sound.playOnAwake = false;
                }
            }
            if (actor.Sound && actor.Sound.clip) actor.Sound.PlayOneShot(actor.Sound.clip, .6f);
        }
    }
}
